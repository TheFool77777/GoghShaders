using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppProject.HomeScene.RoomScene.RoomEnvironmentObject;
using Il2CppProject.HomeScene.RoomScene.RoomItemObject;
using Il2CppVolumetricLights;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GoghShaders.Core
{
    internal static class AgyRenderManager
    {
        private const int MaxShaderLights = 128;
        private const int MaxRealLights = 160;   // one light per lamp; this is only a safety ceiling
        // Lamps light the world. Characters keep the game's own character light: a lamp in their per-object light list
        // pushes that light out and the character goes dark.
        private const int LampCullingMask = ~((1 << 5) | 0x144400);
        private static float _lastAmbHeadroom = 1f;

        public static bool BundleReady { get; private set; }
        public static string BundleState { get; private set; } = "尚未載入";
        public static bool HasSea { get; private set; }
        public static bool Outdoor => AgyTuning.ForceOutdoor || HasSea || (_hasTerrain && !_hasCeiling);
        public static float SeaLevel { get; private set; } = -0.096f;
        public static float FloorY { get; private set; } = 0f;
        public static int EmitterCount => _emitters.Count;
        public static int ActiveShaderLightCount { get; private set; }
        public static int ActiveRealLightCount { get; private set; }
        public static int ReusedLightTotal => _reusedLights.Count;
        public static int AtmoFramesActive { get; private set; }
        public static int VolLightCount { get; private set; }
        public static int SwitchLampCount { get; private set; }
        public static int MatEmitCount { get; private set; }
        public static int FlameLightCount { get; private set; }
        public static int LocalLightCount { get; private set; }

        private static AssetBundle _loadedBundle;
        private static AssetBundleCreateRequest _req;
        private static string _bundlePath, _dataDir, _loadedTempPath, _pendingTempPath;
        private static bool _loadStarted, _pendingInitial;

        private static Material _skyMat, _waterMat, _atmoMat;
        internal static Material AtmoMaterial => _atmoMat;
        internal static bool AtmoWanted => _atmoWanted;
        private static int _skyMatId;
        private static Texture2D _noiseTex;
        private static Texture3D _cloud3D;
        private static Mesh _oceanMesh;

        // Sky swap tracking
        private static Material _gSkyMeshMat, _gSkyboxMat;
        private static bool _skyMeshSwapped, _skyboxSwapped;
        private static bool _skyCubeValid;
        private static Color _skyCubeTint = Color.white;
        private static int _skyCubeMips;
        private static Vector4 _skyRot0 = new Vector4(1, 0, 0, 0);
        private static Vector4 _skyRot1 = new Vector4(0, 1, 0, 1);
        private static Vector4 _skyRot2 = new Vector4(0, 0, 1, 0);

        // 3D Ocean replacement & hidden vanilla water/shore-wave tracking
        private static GameObject _oceanGo;
        private static MeshRenderer _oceanMr;
        private static Vector3 _seaCenter = new Vector3(-3.05f, 0f, -2.79f);
        private static readonly Dictionary<int, Renderer> _hiddenSeas = new Dictionary<int, Renderer>();
        // Game objects adjusted while the mod is on; all are put back when it is off.
        private static readonly Dictionary<int, KeyValuePair<Material, int>> _promoted = new Dictionary<int, KeyValuePair<Material, int>>();
        private static readonly Dictionary<int, KeyValuePair<MeshRenderer, int>> _domes = new Dictionary<int, KeyValuePair<MeshRenderer, int>>();

        // Cut-out toon materials that write depth are solid surfaces (floors, lattices, plants in pots); the game draws
        // them with the transparent things, after scene lighting effects. Draw them with the solid scene instead.
        // Pictures a player lays down as a floor (large, flat image stickers) are surfaces of the room like any other.
        // Upright ones (posters, screens) are left as the game draws them.
        private static void TryPromoteSticker(Renderer r, Material m)
        {
            int q = m.renderQueue;
            if (q <= 2500 || q >= 3100) return;
            int id = m.GetInstanceID();
            if (!_promoted.ContainsKey(id))
            {
                if (!string.Equals(r.name, "AirStickerRenderer", StringComparison.Ordinal)) return;
                var sh = m.shader;
                if (sh == null || sh.name.IndexOf("RealToon", StringComparison.OrdinalIgnoreCase) < 0) return;
                var sz = r.bounds.size;
                float wide = Mathf.Max(sz.x, sz.z);
                if (sz.x * sz.z < 1.0f || sz.y > wide * 0.12f) return;
                _promoted[id] = new KeyValuePair<Material, int>(m, q);
            }
            m.renderQueue = 2499;
        }

        private static void TryPromote(Material m)
        {
            int q = m.renderQueue;
            if (q <= 2500 || q >= 3100) return;
            int id = m.GetInstanceID();
            if (!_promoted.ContainsKey(id))
            {
                var sh = m.shader;
                if (sh == null || sh.name.IndexOf("RealToon", StringComparison.OrdinalIgnoreCase) < 0) return;
                if (!m.HasProperty("_ZWrite") || m.GetFloat("_ZWrite") < 0.5f) return;
                if (!m.IsKeywordEnabled("N_F_CO_ON")) return;
                if (m.HasProperty("_Opacity") && m.GetFloat("_Opacity") < 0.98f) return;
                _promoted[id] = new KeyValuePair<Material, int>(m, q);
            }
            m.renderQueue = 2460 + Mathf.Clamp(q - 3000, 0, 30);
        }

        // The game's rain puts a huge lit dome over the sky. With our own sky it only has to keep casting its shadow.
        private static bool IsRainDome(MeshRenderer r)
        {
            var t = r.transform.parent;
            bool under = false;
            for (int d = 0; t != null && d < 4; d++, t = t.parent)
            {
                string n = t.name;
                if (n != null && n.StartsWith("P_RoomRain", StringComparison.OrdinalIgnoreCase)) { under = true; break; }
            }
            if (!under) return false;
            var sz = r.bounds.size;
            return sz.x > 500f && sz.y > 500f;
        }

        private static void RestorePromoted()
        {
            foreach (var kv in _promoted) { try { if (kv.Value.Key != null) kv.Value.Key.renderQueue = kv.Value.Value; } catch { } }
            _promoted.Clear();
        }

        private static void RestoreDomes()
        {
            foreach (var kv in _domes)
            {
                try
                {
                    var r = kv.Value.Key; if (r == null) continue;
                    if (kv.Value.Value < 0) r.enabled = true; else r.shadowCastingMode = (ShadowCastingMode)kv.Value.Value;
                }
                catch { }
            }
            _domes.Clear();
            RestoreRainParticles();
            RestoreMeteors();
            RestoreAurora();
        }

        // The game's own rain streaks (stretched white particles) are replaced by the mod's rain while the atmosphere is on.
        private static readonly List<ParticleSystemRenderer> _rainPs = new List<ParticleSystemRenderer>();
        private static void RestoreRainParticles()
        {
            for (int i = 0; i < _rainPs.Count; i++) { try { var pr = _rainPs[i]; if (pr != null) pr.enabled = true; } catch { } }
            _rainPs.Clear();
        }
        // The game's own shooting stars are drawn over everything: under our rain clouds they are hidden.
        private static readonly List<ParticleSystemRenderer> _metPs = new List<ParticleSystemRenderer>();
        private static void RestoreMeteors()
        {
            for (int i = 0; i < _metPs.Count; i++) { try { var pr = _metPs[i]; if (pr != null) pr.enabled = true; } catch { } }
            _metPs.Clear();
        }
        // The room's own aurora (a particle ribbon drawn over everything, also over our clouds) is replaced by one the sky
        // draws itself, behind the clouds.
        private static readonly List<ParticleSystemRenderer> _aurPs = new List<ParticleSystemRenderer>();
        private static void RestoreAurora()
        {
            for (int i = 0; i < _aurPs.Count; i++) { try { var pr = _aurPs[i]; if (pr != null) pr.enabled = true; } catch { } }
            _aurPs.Clear();
        }
        private static bool AuroraHere()
        {
            for (int i = 0; i < _aurPs.Count; i++) { try { var pr = _aurPs[i]; if (pr != null && pr.gameObject.activeInHierarchy) return true; } catch { } }
            return false;
        }
        private static void HideGameRainParticles(bool rain, bool meteors, bool aurora)
        {
            var arr = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<ParticleSystemRenderer>(), FindObjectsSortMode.None);
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                var pr = arr[i] != null ? arr[i].TryCast<ParticleSystemRenderer>() : null;
                if (pr == null || !pr.enabled || !pr.gameObject.activeInHierarchy) continue;
                bool stretch = pr.renderMode == ParticleSystemRenderMode.Stretch;
                int kind = 0; var t = pr.transform;
                for (int d = 0; t != null && d < 6; d++, t = t.parent)
                {
                    string n = t.name;
                    if (n == null) continue;
                    if (rain && stretch && n.StartsWith("P_RoomRain", StringComparison.OrdinalIgnoreCase)) { kind = 1; break; }
                    // (and the aurora of the meadow: it glowed green through the rain clouds)
                    if (aurora && n.StartsWith("PT_Aurora", StringComparison.OrdinalIgnoreCase)) { kind = 3; break; }
                    if (meteors && (n.StartsWith("PT_Meteor", StringComparison.OrdinalIgnoreCase) || n.StartsWith("PT_Aurora", StringComparison.OrdinalIgnoreCase))) { kind = 2; break; }
                }
                if (kind == 0) continue;
                pr.enabled = false; if (kind == 1) _rainPs.Add(pr); else if (kind == 3) _aurPs.Add(pr); else _metPs.Add(pr);
            }
        }
        public static bool HasSky => _skyMat != null && AgyTuning.UseSky;
        public static string DumpFx()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                var arr = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Renderer>(), FindObjectsSortMode.None);
                var seen = new HashSet<string>();
                for (int i = 0; arr != null && i < arr.Length; i++)
                {
                    var r = arr[i] != null ? arr[i].TryCast<Renderer>() : null;
                    if (r == null || !r.gameObject.activeInHierarchy) continue;
                    bool ps = r.TryCast<ParticleSystemRenderer>() != null, tr = r.TryCast<TrailRenderer>() != null, ln = r.TryCast<LineRenderer>() != null;
                    if (!ps && !tr && !ln) continue;
                    string path = r.name; var t = r.transform.parent;
                    for (int d = 0; t != null && d < 3; d++, t = t.parent) path = t.name + '/' + path;
                    var m = r.sharedMaterial;
                    string line = (ps ? 'P' : tr ? 'T' : 'L') + ' ' + (r.enabled ? 1 : 0) + ' ' + path + " | " + (m != null ? m.name + " q" + m.renderQueue + ' ' + (m.shader != null ? m.shader.name : "") : '-');
                    if (seen.Add(line)) sb.AppendLine(line);
                }
            }
            catch (Exception ex) { sb.AppendLine("ERR " + ex.Message); }
            try
            {
                var arr2 = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<MeshRenderer>(), FindObjectsSortMode.None);
                var seen2 = new HashSet<string>();
                for (int i = 0; arr2 != null && i < arr2.Length; i++)
                {
                    var r = arr2[i] != null ? arr2[i].TryCast<MeshRenderer>() : null;
                    if (r == null || !r.gameObject.activeInHierarchy) continue;
                    var b = r.bounds; float sz = Mathf.Max(b.size.x, b.size.z);
                    if (sz < 120f && b.center.magnitude < 150f) continue;
                    string path = r.name; var t = r.transform.parent;
                    for (int d = 0; t != null && d < 3; d++, t = t.parent) path = t.name + "/" + path;
                    var m = r.sharedMaterial;
                    string line = "BIG " + (r.enabled ? 1 : 0) + " " + path + " | size " + b.size.x.ToString("F0") + "x" + b.size.y.ToString("F0") + "x" + b.size.z.ToString("F0") + " c " + b.center.x.ToString("F0") + "," + b.center.y.ToString("F0") + "," + b.center.z.ToString("F0") + " | " + (m != null ? m.name + " q" + m.renderQueue + " " + (m.shader != null ? m.shader.name : "") : "-");
                    if (seen2.Add(line)) sb.AppendLine(line);
                }
            }
            catch (Exception ex) { sb.AppendLine("ERR2 " + ex.Message); }
            try
            {
                var arr3 = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<MeshRenderer>(), FindObjectsSortMode.None);
                int nE = 0;
                for (int i = 0; arr3 != null && i < arr3.Length && nE < 90; i++)
                {
                    var r = arr3[i] != null ? arr3[i].TryCast<MeshRenderer>() : null;
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var b = r.bounds; if (b.center.magnitude > 9f) continue;
                    var m = r.sharedMaterial; if (m == null) continue;
                    bool em = m.IsKeywordEnabled("_EMISSION"), sl = m.IsKeywordEnabled("N_F_SL_ON");
                    float mc = 0f; try { if (m.HasProperty("_MainColor")) { var c = m.GetColor("_MainColor"); mc = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); } } catch { }
                    float ec = 0f; try { if (m.HasProperty("_EmissionColor")) { var c = m.GetColor("_EmissionColor"); ec = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); } } catch { }
                    float si = 0f; try { if (m.HasProperty("_SelfLitIntensity")) si = m.GetFloat("_SelfLitIntensity"); } catch { }
                    if (!em && !sl && mc < 1.3f && ec < 0.3f) continue;
                    string path = r.name; var t = r.transform.parent;
                    for (int d = 0; t != null && d < 2; d++, t = t.parent) path = t.name + "/" + path;
                    sb.AppendLine("EMI " + path + " | " + m.name + " | " + (m.shader != null ? m.shader.name : "") + " | em=" + (em ? 1 : 0) + " sl=" + (sl ? 1 : 0) + " mc=" + mc.ToString("F2") + " ec=" + ec.ToString("F2") + " si=" + si.ToString("F2") + " c " + b.center.x.ToString("F1") + "," + b.center.y.ToString("F1") + "," + b.center.z.ToString("F1"));
                    nE++;
                }
            }
            catch (Exception ex) { sb.AppendLine("ERR3 " + ex.Message); }
            try
            {
                var sws = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<SwitchRoomLightBehaviour>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; sws != null && i < sws.Length; i++)
                {
                    var sw = sws[i] != null ? sws[i].TryCast<SwitchRoomLightBehaviour>() : null;
                    if (sw == null) continue;
                    string path = sw.name; var t = sw.transform.parent;
                    for (int d = 0; t != null && d < 2; d++, t = t.parent) path = t.name + "/" + path;
                    var dl = sw._lightSwitchDataList; int nd = dl != null ? dl.Count : 0;
                    sb.AppendLine("SW " + path + " act=" + (sw.gameObject.activeInHierarchy ? 1 : 0) + " items=" + nd + " pos " + sw.transform.position.x.ToString("F1") + "," + sw.transform.position.y.ToString("F1") + "," + sw.transform.position.z.ToString("F1"));
                    for (int d = 0; d < nd; d++)
                    {
                        var it = dl[d]; if (it == null) continue;
                        Renderer mr = it._lightMaterial != null ? it._lightMaterial._renderer : null;
                        var occ = it._onMaterialColorChange;
                        string cur = "";
                        try { var ms = mr != null ? mr.sharedMaterials : null; for (int k = 0; ms != null && k < ms.Length; k++) cur += (ms[k] != null ? ms[k].name : "null") + ";"; } catch { }
                        sb.AppendLine("  SWI on=" + (it._currentIsOn ? 1 : 0) + " r=" + (mr != null ? mr.name : "null") + " onMat=" + (it._onMaterial != null ? it._onMaterial.name : "-") + " offMat=" + (it._offMaterial != null ? it._offMaterial.name : "-") + " cur=" + cur + " occ=" + occ.r.ToString("F2") + "," + occ.g.ToString("F2") + "," + occ.b.ToString("F2"));
                    }
                }
                var ls = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Light>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; ls != null && i < ls.Length; i++)
                {
                    var l = ls[i] != null ? ls[i].TryCast<Light>() : null;
                    if (l == null || l.type == LightType.Directional) continue;
                    string path = l.name; var t = l.transform.parent;
                    for (int d = 0; t != null && d < 3; d++, t = t.parent) path = t.name + "/" + path;
                    sb.AppendLine("LGT " + path + " act=" + (l.gameObject.activeInHierarchy ? 1 : 0) + " en=" + (l.enabled ? 1 : 0) + " int=" + l.intensity.ToString("F2") + " rng=" + l.range.ToString("F1") + " pos " + l.transform.position.x.ToString("F1") + "," + l.transform.position.y.ToString("F1") + "," + l.transform.position.z.ToString("F1"));
                }
            }
            catch (Exception ex) { sb.AppendLine("ERR4 " + ex.Message); }
            return sb.ToString();
        }
        // The game's own cloud models float in front of our sky (and turn into dark blobs in rain).
        private static bool IsGameCloud(MeshRenderer r)
        {
            var m = r.sharedMaterial;
            if (m == null) return false;
            string mn = m.name;
            if (mn == null) return false;
            // (the giant "g" drawn across the meadow sky belongs with them: its end sits inside a game cloud, and without that
            //  cloud it is a hard-edged off-colour wedge with a white rim sticking out of our sky)
            if (!mn.StartsWith("M_Cloud", StringComparison.OrdinalIgnoreCase) && !mn.StartsWith("M_g_big", StringComparison.OrdinalIgnoreCase)) return false;
            return r.bounds.center.magnitude > 60f;
        }
        private static float _manyLampsK = 1f;
        public static int PromotedCount => _promoted.Count;
        public static int DomeCount => _domes.Count;
        private static readonly Dictionary<int, Renderer> _hiddenWaves = new Dictionary<int, Renderer>();
        private static bool _opaqueForced;
        private static bool _copyDepthForced;
        private static CopyDepthMode _gCopyDepthMode;
        private static UniversalRenderer _copyDepthRenderer;
        private static UniversalRendererData _copyDepthData;
        private static bool _hasTerrain, _hasCeiling, _terrainTypeTried;
        private static Il2CppSystem.Type _terrainType;

        // Unified local light emitters (VolumetricLight + SwitchRoomLight + SwitchRoomLighting + Emissive/SelfLit)
        private sealed class EmitterRec
        {
            public string Label;
            public Renderer WatchRenderer;
            public GameObject WatchGo;
            public Vector3 Pos;
            public Vector3 Dir;          // Unit aim dir (down or spot forward)
            public float SpotCos;        // <= -0.5 omnidirectional, > -0.5 spotlight/downlight cone cos
            public float Range;
            public Color LinearCol;      // Calibrated linear HDR color
            public float FlickerPhase;   // > 0 organic candle/lantern flicker, <= 0 steady LED/screen
            public float Priority;
            public bool CanSpawnRealLight;
            public bool WarmFlame;
        }
        private sealed class BulbMatRec
        {
            public Material Mat;
            public Color OrigEmission;
            public Color OrigMain;
            public bool HasEmission;
            public bool HasMain;
            public bool OrigKeyword;
            public bool UseWarmFallback;
            public bool Boosted;
        }
        private sealed class ReusedLightRec
        {
            public int Id;
            public string Label;
            public Light L;
            public GameObject WatchGo;
            public bool OrigGoActive;
            public bool OrigEnabled;
            public float OrigRange;
            public float OrigInt;
            public int OrigMask;
            public LightShadows OrigShadows;
            public float OrigShadowStr;
            public float TargetRange;
            public float BaseTargetInt;
            public float CurInt;
            public bool WantOn;
            public bool WantShadow;
            public bool Modified;
            public float Priority;
        }
        private sealed class PooledLightSlot
        {
            public GameObject Go;
            public Light L;
            public int LightId;
            public string AssignedLabel;
            public Vector3 SourcePos;
            public Vector3 TargetPos;
            public Vector3 TargetDir;
            public bool IsSpot;
            public float SpotAngle;
            public Color TargetCol;
            public float TargetRange;
            public float BaseTargetInt;
            public float CurInt;
            public float FlickerSeed;
            public bool WantOn;
            public bool WantShadow;
        }

        private static List<EmitterRec> _emitters = new List<EmitterRec>();
        private static HashSet<int> _switchedOffIds = new HashSet<int>();
        // A scene scan builds into these and swaps them in when it finishes, so lamps never drop out mid-scan.
        private static List<EmitterRec> _emTarget;
        private static HashSet<int> _swTarget;
        private static List<EmitterRec> EmT => _emTarget ?? _emitters;
        private static HashSet<int> SwT => _swTarget ?? _switchedOffIds;
        // The scan walks every MeshRenderer of the room (some 1,700 in a big room, ~60 us each). Done in one go it
        // was a 100-120 ms frame every 5 s; it now runs a slice per frame within a small time budget.
        private static IEnumerator<bool> _scanIter;
        private static readonly System.Diagnostics.Stopwatch _scanSw = new System.Diagnostics.Stopwatch();
        private const double ScanBudgetMs = 1.2;
        private static bool ScanBudgetHit => _scanSw.Elapsed.TotalMilliseconds > ScanBudgetMs;
        private static bool _scanForced = true;
        private static float _nextForcedScan;
        private static int _sceneSig = -1;
        private static bool SceneSignatureChanged()
        {
            int sig = -1;
            try { var all = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<MeshRenderer>(), FindObjectsInactive.Exclude, FindObjectsSortMode.None); sig = all != null ? all.Length : 0; } catch { }
            int lamps = LampStateHash();
            if (sig == _sceneSig && sig >= 0 && lamps == _lampSig) return false;
            _sceneSig = sig; _lampSig = lamps;
            return true;
        }
        // A switched lamp keeps its renderers; what changes is its on/off state. The switches seen by the last scan are
        // read directly (a few field reads each). (Harmony hooks on the switch methods crashed the game during room load.)
        private static int _lampSig;
        private static readonly List<SwitchRoomLightBehaviour> _seenSwitches = new List<SwitchRoomLightBehaviour>();
        private static readonly List<SwitchRoomLightingBehaviour> _seenEnvSwitches = new List<SwitchRoomLightingBehaviour>();
        private static int LampStateHash()
        {
            int h = 17;
            try
            {
                for (int i = 0; i < _seenSwitches.Count; i++)
                {
                    var sw = _seenSwitches[i];
                    if (sw == null || !sw) { h = h * 31 + 7; continue; }
                    var dl = sw._lightSwitchDataList;
                    for (int d = 0; dl != null && d < dl.Count; d++) { var it = dl[d]; h = h * 31 + (it != null && it._currentIsOn ? 1 : 0); }
                    var al = sw._lightSwitchActivationObjectList;
                    for (int a = 0; al != null && a < al.Count; a++) { var go = al[a]; h = h * 31 + (go != null && go.activeSelf ? 1 : 0); }
                }
                for (int i = 0; i < _seenEnvSwitches.Count; i++)
                {
                    var sw = _seenEnvSwitches[i];
                    if (sw == null || !sw) { h = h * 31 + 7; continue; }
                    var on = sw._onLightGameObject; var off = sw._offLightGameObject;
                    h = h * 31 + (on != null && on.activeSelf ? 1 : 0); h = h * 31 + (off != null && off.activeSelf ? 1 : 0);
                }
            }
            catch { h ^= 0x5bd1e995; }
            return h;
        }
        private static void AbortScan() { _scanIter = null; _emTarget = null; _swTarget = null; }
        private static void PumpScan()
        {
            if (_scanIter == null) return;
            _scanSw.Restart();
            try
            {
                while (true)
                {
                    if (!_scanIter.MoveNext()) { _scanIter = null; break; }
                    if (ScanBudgetHit) break;
                }
            }
            catch (Exception ex) { AbortScan(); Once("scene", ex); }
        }
        private static readonly Dictionary<int, BulbMatRec> _bulbMats = new Dictionary<int, BulbMatRec>();
        private static readonly Dictionary<int, ReusedLightRec> _reusedLights = new Dictionary<int, ReusedLightRec>();
        private static readonly List<PooledLightSlot> _poolLights = new List<PooledLightSlot>();
        private static readonly HashSet<int> _managedLightIds = new HashSet<int>();
        private static float _nextRealLightRank;
        private static Il2CppStructArray<Vector4> _glowPosArr, _glowColArr, _glowDirArr, _glowAuxArr, _glowLitArr;
        private static string _lastSceneLog = "";

        public static bool IsManagedLampLight(int lightInstanceId) => _managedLightIds.Contains(lightInstanceId);

        // URP Atmosphere FullScreenPassRendererFeature
        private static FullScreenPassRendererFeature _feature;
        private static bool _featureActive, _atmoWanted, _cameraHookOk, _atmoActiveLogged;
        private static Il2CppSystem.Action<ScriptableRenderContext, Camera> _beginCamDel;
        private static float _nextScan, _nextGlowSelect, _nextFeatureCheck, _nextSlowTick;
        private static int _scanCount;

        private static readonly HashSet<string> _loggedOnce = new HashSet<string>();

        private static void Once(string key, Exception ex)
        {
            if (_loggedOnce.Add(key))
                MelonLogger.Warning($"[AgyGfx] {key}: {ex.GetType().Name}: {ex.Message}");
        }

        public static void OnSceneLoaded()
        {
            _sceneSig = -1;
            _scanForced = true;
            _nextScan = 0f;
            _scanCount = 0;
            _nextGlowSelect = 0f;
            _nextRealLightRank = 0f;
            AtmoFramesActive = 0;
            _atmoActiveLogged = false;
            ClearSpawnedLights();
            AbortScan();
            _emitters.Clear();
        }

        public static void OnStateChanged()
        {
            AbortScan();
            _nextScan = 0f;
            _scanCount = 0;
            _nextGlowSelect = 0f;
            _nextFeatureCheck = 0f;
        }

        public static void OnPipelineAssetChanged()
        {
            _opaqueForced = false;
            RestoreCopyDepth();
            try { if (_feature != null && _featureActive) _feature.SetActive(false); } catch { }
            _featureActive = false;
            _nextFeatureCheck = 0f;
        }

        // ================================================================== Loading & Live Hot-Reload
        public static void BeginLoad(string bundlePath)
        {
            if (_loadStarted) return;
            _loadStarted = true;
            _bundlePath = bundlePath;
            _dataDir = Path.GetDirectoryName(bundlePath);
            StartAsyncLoad(initial: true);
        }

        public static bool ReloadBundle()
        {
            if (string.IsNullOrEmpty(_bundlePath) || _req != null) return false;
            return StartAsyncLoad(initial: false);
        }

        private static bool StartAsyncLoad(bool initial)
        {
            try
            {
                // The bundle is embedded in GoghShaders.dll itself: Unity reads it straight out of the DLL file at its offset,
                // through the same native LoadFromFileAsync the game supports (nothing is copied or written anywhere).
                if (!EmbeddedResource.TryLocate(_bundlePath, "GoghShaders.pack.shaders.bundle", out long offset, out _))
                {
                    BundleState = "找不到 shaders.bundle";
                    MelonLogger.Warning($"[AgyGfx] Effects not found inside {_bundlePath}");
                    return false;
                }

                // Unload existing bundle first so Unity allows loading a fresh copy of the same asset archive
                if (_loadedBundle != null)
                {
                    try { _loadedBundle.Unload(false); } catch { }
                    _loadedBundle = null;
                }
                _loadedTempPath = null;
                _pendingTempPath = null;
                _pendingInitial = initial;
                _req = AssetBundle.LoadFromFileAsync_Internal(_bundlePath, 0u, (ulong)offset);
                BundleState = initial ? "載入中..." : "重載中...";
                return _req != null;
            }
            catch (Exception ex)
            {
                BundleState = "初始化異常";
                MelonLogger.Warning($"[AgyGfx] StartAsyncLoad failed: {ex}");
                return false;
            }
        }

        private static void PollLoad()
        {
            if (_req == null || !_req.isDone) return;
            var req = _req;
            _req = null;
            bool initial = _pendingInitial;
            string livePath = _pendingTempPath;
            _pendingTempPath = null;

            try
            {
                var bundle = req.assetBundle;
                if (bundle == null)
                {
                    BundleState = "Bundle 版本不相容";
                    MelonLogger.Warning("[AgyGfx] Player rejected shaders.bundle.");
                    if (!string.IsNullOrEmpty(livePath)) try { if (File.Exists(livePath)) File.Delete(livePath); } catch { }
                    return;
                }
                _loadedBundle = bundle;
                _loadedTempPath = livePath;

                var skySh  = LoadAsset<Shader>(bundle, "assets/runtimeshaders/agy_runtimesky.shader");
                var watSh  = LoadAsset<Shader>(bundle, "assets/runtimeshaders/agy_runtimewater.shader");
                var atmoSh = LoadAsset<Shader>(bundle, "assets/runtimeshaders/agy_runtimeatmosphere.shader");

                bool hadSkyMesh = _skyMeshSwapped;
                bool hadSkybox = _skyboxSwapped;
                if (!initial) RestoreSky();

                var oldSky = _skyMat;
                var oldWat = _waterMat;
                var oldAtm = _atmoMat;

                _skyMat   = MakeMat(skySh, "AGY_RuntimeSky");
                _waterMat = MakeMat(watSh, "AGY_RuntimeWater");
                _atmoMat  = MakeMat(atmoSh, "AGY_RuntimeAtmosphere");
                _skyMatId = _skyMat != null ? _skyMat.GetInstanceID() : 0;

                if (_noiseTex == null)  _noiseTex  = LoadNoise2D(EmbeddedResource.Read("GoghShaders.pack.agy_noise2d.bin"));
                if (_cloud3D == null)   _cloud3D   = LoadCloud3D(EmbeddedResource.Read("GoghShaders.pack.agy_cloud3d.bin"));
                if (_oceanMesh == null) _oceanMesh = BuildRadialOceanMesh();

                if (_oceanMr != null && _waterMat != null) _oceanMr.sharedMaterial = _waterMat;
                if (_feature != null && _atmoMat != null)
                {
                    _feature.passMaterial = _atmoMat;
                    _feature.Create();
                }

                if (oldSky != null) try { UnityEngine.Object.Destroy(oldSky); } catch { }
                if (oldWat != null) try { UnityEngine.Object.Destroy(oldWat); } catch { }
                if (oldAtm != null) try { UnityEngine.Object.Destroy(oldAtm); } catch { }

                BundleReady = (_skyMat != null || _waterMat != null || _atmoMat != null) && _noiseTex != null && _cloud3D != null;
                BundleState = $"Sky:{(_skyMat != null ? "OK" : "NO")} Water:{(_waterMat != null && _oceanMesh != null ? "OK" : "NO")} Atmo:{(_atmoMat != null ? "OK" : "NO")} 3D:{(_cloud3D != null ? "OK" : "NO")}";
                MelonLogger.Msg($"[AgyGfx] {(initial ? "Loaded" : "Hot-reloaded")}: {BundleState}");

                if (_atmoMat != null) HookCameraCallback();
                if (!initial && (hadSkyMesh || hadSkybox)) TickSky();
                AgyEnvController.RequestRefresh();
                OnStateChanged();
            }
            catch (Exception ex)
            {
                BundleState = "初始化異常";
                MelonLogger.Warning($"[AgyGfx] PollLoad failed: {ex}");
            }
        }

        private static Texture2D LoadNoise2D(byte[] bytes)
        {
            if (bytes == null) { MelonLogger.Warning("[AgyGfx] Missing agy_noise2d.bin inside the DLL"); return null; }
            var tex = new Texture2D(256, 256, TextureFormat.RGBA32, true, true);
            tex.name = "AGY_Noise2D";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            // Notice: GetRawTextureData() from Unity Editor includes all mip levels! Load mip 0 (256*256*4 = 262144 bytes) cleanly.
            var mip0 = new Il2CppStructArray<Color32>(256 * 256);
            for (int i = 0; i < 256 * 256; i++)
            {
                int o = i * 4;
                mip0[i] = new Color32(bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]);
            }
            tex.SetPixels32(mip0);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture3D LoadCloud3D(byte[] bytes)
        {
            if (bytes == null) { MelonLogger.Warning("[AgyGfx] Missing agy_cloud3d.bin inside the DLL"); return null; }
            const int S = 64;
            var tex = new Texture3D(S, S, S, TextureFormat.RGBA32, true);
            tex.name = "AGY_Cloud3D";
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            var arr = new Il2CppStructArray<Color32>(S * S * S);
            for (int i = 0; i < S * S * S; i++)
            {
                int o = i * 4;
                arr[i] = new Color32(bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3]);
            }
            tex.SetPixels32(arr);
            tex.Apply(true, true);
            return tex;
        }

        private static Mesh BuildRadialOceanMesh()
        {
            const int segs = 128;
            var radii = new List<float> { 0f, 3f };
            for (float r = 6f; r <= 32f; r += 0.38f) radii.Add(r);
            for (float r = 32.7f; r <= 48f; r += 0.85f) radii.Add(r);
            float cur = 48f, step = 1.2f;
            while (cur < 420f)
            {
                cur += step;
                radii.Add(Mathf.Min(cur, 420f));
                step *= 1.16f;
            }

            int ringCount = radii.Count;
            var verts = new Il2CppStructArray<Vector3>(ringCount * segs);
            var uvs = new Il2CppStructArray<Vector2>(ringCount * segs);
            for (int ri = 0; ri < ringCount; ri++)
            {
                float r = radii[ri];
                for (int si = 0; si < segs; si++)
                {
                    float ang = (si / (float)segs) * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * r;
                    float z = Mathf.Sin(ang) * r;
                    int idx = ri * segs + si;
                    verts[idx] = new Vector3(x, 0f, z);
                    uvs[idx] = new Vector2(x * 0.01f, z * 0.01f);
                }
            }

            int triCount = (ringCount - 1) * segs * 6;
            var tris = new Il2CppStructArray<int>(triCount);
            int ti = 0;
            for (int ri = 0; ri < ringCount - 1; ri++)
            {
                int r0 = ri * segs, r1 = (ri + 1) * segs;
                for (int si = 0; si < segs; si++)
                {
                    int sNext = (si + 1) % segs;
                    int a = r0 + si, b = r0 + sNext, c = r1 + si, d = r1 + sNext;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh();
            mesh.name = "AGY_RadialOceanMesh";
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(900f, 20f, 900f));
            return mesh;
        }

        private static T LoadAsset<T>(AssetBundle bundle, string path) where T : UnityEngine.Object
        {
            try
            {
                var o = bundle.LoadAsset(path, Il2CppType.Of<T>());
                return o != null ? o.TryCast<T>() : null;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[AgyGfx] LoadAsset {path}: {ex.Message}");
                return null;
            }
        }

        private static Material MakeMat(Shader sh, string name)
        {
            if (sh == null || !sh.isSupported) return null;
            sh.hideFlags = HideFlags.HideAndDontSave;
            var m = new Material(sh) { name = name, hideFlags = HideFlags.HideAndDontSave };
            return m;
        }

        // ================================================================== Per Frame
        public static void Update(float now, float dt)
        {
            PollLoad();
            if (!AgyEnvController.Active)
            {
                AgyAvatarMask.Tick(false);
                _atmoWanted = false;
                return;
            }

            // Always run real lights & scene scan even if shader bundle isn't loaded yet
            try { UpdateBulbLights(); } catch (Exception ex) { Once("bulblights", ex); }
            try { TickRealLights(now, dt); } catch (Exception ex) { Once("reallights", ex); }
            AgyCover.Tick(now);
            if (BundleReady)
            {
                try { PushGlobals(now); } catch (Exception ex) { Once("globals", ex); }
                _atmoWanted = AgyTuning.UseAtmo && _atmoMat != null && _cameraHookOk;
            }
            else
            {
                _atmoWanted = false;
            }

            AgyAvatarMask.Tick(_atmoWanted);
            PumpScan();

            if (now < _nextSlowTick) return;
            _nextSlowTick = now + 0.1f;

            if (BundleReady)
            {
                try { Shader.SetGlobalTexture(Sid.PAGY_NoiseTex, _noiseTex); Shader.SetGlobalTexture(Sid.PAGY_Cloud3D, _cloud3D); } catch { }
                try { TickSky(); } catch (Exception ex) { Once("sky", ex); }
            }
            try { TickScene(now); } catch (Exception ex) { Once("scene", ex); }
            if (BundleReady)
            {
                try { TickGlowSelect(now); } catch (Exception ex) { Once("glow", ex); }
                try { TickFeature(now); } catch (Exception ex) { Once("feature", ex); }
            }
        }

        // The shaders carry their rain / snow / wet-ground / fireworks code in a keyword variant (AGY_WX). Without it the
        // compiler drops that code: the same picture (every one of those paths returns its input when its amount is 0),
        // about 0.5-0.7 ms less GPU per frame. It is switched on whenever any of those amounts is above zero.
        private static int _wxMatSig;
        private static bool _wxOn;
        private static void SyncWeatherKeyword(AgyMood md)
        {
            bool wx = md.Rain > 0f || md.RainVeil > 0f || md.WetGround > 0f || AgyWeather.Snow > 0f || AgyWeather.Fireworks > 0f;
            int sig = (_atmoMat != null ? _atmoMat.GetInstanceID() : 0) ^ ((_skyMat != null ? _skyMat.GetInstanceID() : 0) * 31) ^ ((_waterMat != null ? _waterMat.GetInstanceID() : 0) * 131);
            if (wx == _wxOn && sig == _wxMatSig) return;
            _wxOn = wx; _wxMatSig = sig;
            foreach (var m in new[] { _atmoMat, _skyMat, _waterMat })
            {
                if (m == null) continue;
                if (wx) m.EnableKeyword("AGY_WX"); else m.DisableKeyword("AGY_WX");
            }
        }

        private static void PushGlobals(float now)
        {
            var md = AgyPresets.Current;
            SyncWeatherKeyword(md);
            Vector3 sunDir = AgyEnvController.ActiveCelestialDir;
            // Ensure visual sky body stays smoothly visible if directional light dips slightly below horizon
            Vector3 visualSun = sunDir.y < 0.04f ? new Vector3(sunDir.x, 0.06f, sunDir.z).normalized : sunDir;

            Shader.SetGlobalVector(Sid.PAGY_CelestialDir, new Vector4(visualSun.x, visualSun.y, visualSun.z, md.IsNight));
            Shader.SetGlobalVector(Sid.PAGY_CelestialCol, new Vector4(md.CelestialCol.r, md.CelestialCol.g, md.CelestialCol.b, md.CoronaGlow));
            Shader.SetGlobalVector(Sid.PAGY_SkyZenith, new Vector4(md.SkyZenith.r, md.SkyZenith.g, md.SkyZenith.b, md.Overcast));
            Shader.SetGlobalVector(Sid.PAGY_SkyMid, new Vector4(md.SkyMid.r, md.SkyMid.g, md.SkyMid.b, md.Stars));
            Shader.SetGlobalVector(Sid.PAGY_SkyHorizon, new Vector4(md.SkyHorizon.r, md.SkyHorizon.g, md.SkyHorizon.b, md.MilkyWay));
            Shader.SetGlobalVector(Sid.PAGY_SkyGlow, new Vector4(md.SkyGlow.r, md.SkyGlow.g, md.SkyGlow.b, md.GlowSpread));
            Shader.SetGlobalVector(Sid.PAGY_SkyFx, new Vector4(AuroraHere() ? 1f : 0f, 0f, 0f, 0f));

            float cov = Mathf.Clamp01(md.CloudCover + AgyTuning.CloudCoverOffset);
            Shader.SetGlobalVector(Sid.PAGY_CloudLit, new Vector4(md.CloudLit.r, md.CloudLit.g, md.CloudLit.b, cov));
            Shader.SetGlobalVector(Sid.PAGY_CloudShade, new Vector4(md.CloudShade.r, md.CloudShade.g, md.CloudShade.b, md.CloudDensity));
            Shader.SetGlobalVector(Sid.PAGY_CloudRim, new Vector4(md.CloudRim.r, md.CloudRim.g, md.CloudRim.b, md.Cirrus));
            Color ambRef = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientSkyColor : RenderSettings.ambientEquatorColor;
            Color ambUse = md.IsNight > 0.5f ? ambRef : md.AmbEq;
            Shader.SetGlobalVector(Sid.PAGY_AmbCol, new Vector4(ambUse.r, ambUse.g, ambUse.b, AgyTuning.FreezeTime >= 0f ? AgyTuning.FreezeTime : now));

            float fogMul = Mathf.Max(AgyTuning.FogScale, 0f);
            float groundRefY = HasSea ? SeaLevel : FloorY;
            float aoStr = AgyTuning.UseAo ? md.AoStr * AgyTuning.AoScale : 0f;
            Shader.SetGlobalVector(Sid.PAGY_FogParams, new Vector4(md.FogDensity * fogMul, md.FogStart, md.FogFalloff, md.FogMax));
            Shader.SetGlobalVector(Sid.PAGY_MistParams, new Vector4(md.SeaMist * fogMul, groundRefY, md.FwdScatter, md.RainVeil * fogMul));
            Shader.SetGlobalVector(Sid.PAGY_AtmoParams, new Vector4(aoStr, md.AoRad, md.ShaftStr, md.WetGround));
            Shader.SetGlobalVector(Sid.PAGY_AOTint, new Vector4(md.AoTint.r, md.AoTint.g, md.AoTint.b, md.Rain));

            Shader.SetGlobalVector(Sid.PAGY_WaterDeep, new Vector4(md.WaterDeep.r, md.WaterDeep.g, md.WaterDeep.b, 0.95f));
            Shader.SetGlobalVector(Sid.PAGY_WaterShallow, new Vector4(md.WaterShallow.r, md.WaterShallow.g, md.WaterShallow.b, md.ShoreGlow));
            Shader.SetGlobalVector(Sid.PAGY_WaterAbsorb, new Vector4(md.WaterAbsorb.r, md.WaterAbsorb.g, md.WaterAbsorb.b, 1.10f));
            Shader.SetGlobalVector(Sid.PAGY_WaterWave, new Vector4(md.WaveAmp, md.WaveBump, md.WaveSpeed, md.FoamStr));
            Shader.SetGlobalVector(Sid.PAGY_SeaSkip, new Vector4(AgyTuning.UseSeaSkip && _oceanDrawn && _oceanGo != null && _oceanGo.activeInHierarchy ? 1f : 0f, _seaCenter.x, _seaCenter.z, Mathf.Abs(md.WaveAmp) + 0.02f));
            Shader.SetGlobalVector(Sid.PAGY_WaterOptics, new Vector4(md.ReflStr, md.GlitterStr, md.CausticStr, md.TideAmp));
            Shader.SetGlobalVector(Sid.PAGY_WaterDir, new Vector4(0.80f, 0.60f, md.WetSandGlaze, SeaLevel));
            Shader.SetGlobalVector(Sid.PAGY_WaterSSS, new Vector4(md.WaterSssCol.r, md.WaterSssCol.g, md.WaterSssCol.b, md.WaterSssStr));

            var urp = AgyEnvController.Urp;
            bool opaqueOk = _opaqueForced || (urp != null && urp.supportsCameraOpaqueTexture);
            Shader.SetGlobalVector(Sid.PAGY_RuntimeFlags, new Vector4(
                Outdoor ? 1f : 0f,
                AgyEnvController.SunCastsShadows ? 1f : 0f,
                Mathf.Clamp(AgyTuning.CloudSteps, 24, 72),
                0f)); // Use exact depth-reconstructed normals so all 1,600+ RealToon meshes (which lack DepthNormals) shade 100%!
            Shader.SetGlobalVector(Sid.PAGY_RuntimeTune, new Vector4(
                opaqueOk ? 1f : 0f,
                Mathf.Clamp(AgyTuning.RainScale, 0f, 2f),
                Mathf.Clamp01(AgyTuning.SkyOrigBlend),
                Mathf.Clamp(AgyTuning.ShaftScale, 0f, 2f)));

            Shader.SetGlobalVector(Sid.PAGY_SkyRot0, new Vector4(_skyRot0.x, _skyRot0.y, _skyRot0.z, _skyCubeValid ? 1f : 0f));
            Shader.SetGlobalVector(Sid.PAGY_SkyRot1, _skyRot1);
            Shader.SetGlobalVector(Sid.PAGY_SkyRot2, _skyRot2);
            Shader.SetGlobalVector(Sid.PAGY_SkyCubeTint, new Vector4(_skyCubeTint.r, _skyCubeTint.g, _skyCubeTint.b, 1f));
            // Cloud colour gains for the room-palette sky: (lit, shade, twilight rim, usePalette)
            bool sunsetNow = AgyEnvController.TimeOfDay == 1;
            Shader.SetGlobalFloat(Sid.PAGY_Dusk, sunsetNow ? 1f : 0f);
            float litGain = AgyTuning.SkyLitGain * (md.IsNight > 0.5f ? 0.80f : (sunsetNow ? 0.95f : 1.22f)), shadeGain = md.IsNight > 0.5f ? 0.55f : (sunsetNow ? 0.62f : 0.80f);
            float rimGain = md.IsNight > 0.5f ? 0.18f : (sunsetNow ? 0.35f : 0.0f);
            {
                // Nothing the mod adds may start new bloom: limits follow the game's own bloom threshold for this hour.
                float thr = Mathf.Clamp(AgyEnvController.BloomThr, 0.35f, 0.95f);
                float strong = Mathf.InverseLerp(0.8f, 2.0f, AgyEnvController.BloomInt);
// The game shows scene colour x 2^exposure (x4 by day), so limits are set by what reaches the screen.
                float expMul = Mathf.Pow(2f, AgyEnvController.GameExposure + AgyTuning.ExposureOffset);
                float skyTop = Mathf.Min(Mathf.Lerp(0.92f, Mathf.Min(thr + 0.10f, 0.92f), strong), 0.98f / expMul);
                // (at an hour the game grades with heavy bloom and a raised exposure, the sky round a low sun otherwise ends as one
                //  large flat white area on screen: the meadow at sunset)
                skyTop = Mathf.Min(skyTop, Mathf.Lerp(0.98f, 0.74f, strong) / expMul);
                float addCap = Mathf.Min(thr * 0.92f, 0.90f / expMul);
                Shader.SetGlobalVector(Sid.PAGY_Guard, new Vector4(thr, skyTop, skyTop * 0.62f, addCap));
                // Baseline light a surface already has (ambient + part of the sun/moon): lamp light is scaled by the
                // surface colour this implies. w: the brightest a lamp-lit surface may get on screen (0.92).
                Color ab = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientSkyColor
                         : (RenderSettings.ambientMode == AmbientMode.Trilight ? (RenderSettings.ambientSkyColor + RenderSettings.ambientEquatorColor) * 0.5f
                         : new Color(0.30f, 0.31f, 0.34f) * RenderSettings.ambientIntensity);
                var sunL = AgyEnvController.Sun;
                Color sc = sunL != null ? sunL.color * sunL.intensity * 0.10f : Color.black;
                float lbm = AgyTuning.LampBaseMul;
                // Measured: how bright a white surface in shade really is, relative to that estimate, at each hour.
                Color lbK = md.IsNight > 0.5f ? new Color(0.175f, 0.170f, 0.310f) : (sunsetNow ? new Color(0.50f, 0.36f, 0.26f) : new Color(0.92f, 0.92f, 0.86f));
                // In full clear daylight a lamp adds nothing you can see to ground that lies open to the sky.
                { float sy = md.FallbackSunDir.y; float dayK = Mathf.Clamp01((sy - 0.25f) / 0.11f); dayK = dayK * dayK * (3f - 2f * dayK);
                  Shader.SetGlobalVector(Sid.PAGY_LampDay, new Vector4((1f - Mathf.Clamp01(md.IsNight)) * dayK * (1f - Mathf.Clamp01(md.Rain * 4f)), Mathf.Lerp(1f, AgyTuning.LampIndoor, Mathf.Clamp01(md.IsNight) * _manyLampsK), Mathf.Lerp(1f, AgyTuning.LampIndoorTop, Mathf.Clamp01(md.IsNight) * _manyLampsK), 0f)); }
                Shader.SetGlobalVector(Sid.PAGY_LampBase, new Vector4((ab.r * 0.55f + sc.r) * lbm * lbK.r, (ab.g * 0.55f + sc.g) * lbm * lbK.g, (ab.b * 0.55f + sc.b) * lbm * lbK.b, AgyTuning.LampTop / expMul));
                // Sky, sea and fog colours were authored for a fixed exposure of 2.0 + preset; rescale to the hour's real exposure.
                float authored = Mathf.Pow(2f, 2.0f + AgyPresets.Current.PostExposure);
                Shader.SetGlobalFloat(Sid.PAGY_ExpComp, Mathf.Lerp(1f, Mathf.Clamp(authored / Mathf.Max(expMul, 0.01f), 0.6f, 2.6f), Mathf.Clamp01(AgyTuning.LevelMatch)));
            }
            Shader.SetGlobalVector(Sid.PAGY_SkyPal, new Vector4(litGain, shadeGain, rimGain, (AgyTuning.UseRoomPalette && _skyCubeValid && _skyCubeMips >= 8) ? Mathf.Max(_skyCubeMips - 5f, 3f) : 0f));   // w: blur level (16 texels a face) at which the room's sky gives the colours; 0 = presets (a sky texture without blur levels cannot be used)
        }

        // ================================================================== Sky
        private static void ReadOriginalSky(Material src, Transform mesh)
        {
            _skyCubeValid = false;
            if (src == null || !src.HasProperty("_Tex")) return;
            var tex = src.GetTexture("_Tex");
            if (tex == null || tex.dimension != TextureDimension.Cube) return;

            Color tint = src.HasProperty("_Tint") ? src.GetColor("_Tint") : new Color(0.5f, 0.5f, 0.5f, 1f);
            float exp = src.HasProperty("_Exposure") ? src.GetFloat("_Exposure") : 1f;
            float rot = src.HasProperty("_Rotation") ? src.GetFloat("_Rotation") : 0f;
            _skyCubeTint = new Color(Mathf.Pow(Mathf.Max(tint.r, 0f), 2.2f), Mathf.Pow(Mathf.Max(tint.g, 0f), 2.2f), Mathf.Pow(Mathf.Max(tint.b, 0f), 2.2f), 1f) * (4.59479f * exp);

            float rad = rot * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float w00 = 1, w01 = 0, w02 = 0, w10 = 0, w11 = 1, w12 = 0, w20 = 0, w21 = 0, w22 = 1;
            if (mesh != null)
            {
                var w = mesh.worldToLocalMatrix;
                w00 = w.m00; w01 = w.m01; w02 = w.m02;
                w10 = w.m10; w11 = w.m11; w12 = w.m12;
                w20 = w.m20; w21 = w.m21; w22 = w.m22;
            }
            _skyRot0 = new Vector4(c * w00 + s * w20, c * w01 + s * w21, c * w02 + s * w22, 1f);
            _skyRot1 = new Vector4(w10, w11, w12, c);
            _skyRot2 = new Vector4(-s * w00 + c * w20, -s * w01 + c * w21, -s * w02 + c * w22, s);

            Shader.SetGlobalTexture(Sid.PAGY_SkyCube, tex);
            try { _skyCubeMips = tex.mipmapCount; } catch { _skyCubeMips = 0; }
            _skyCubeValid = true;
        }

        private static void TickSky()
        {
            if (_skyMat == null) return;
            var view = AgyEnvController.View;
            MeshRenderer mesh = view != null ? view._skyBoxMesh : null;
            bool meshOurs = false, meshLive = false;
            if (mesh != null)
            {
                var cur = mesh.sharedMaterial;
                meshOurs = cur != null && cur.GetInstanceID() == _skyMatId;
                if (!meshOurs) _gSkyMeshMat = cur;
                meshLive = mesh.enabled && mesh.gameObject.activeInHierarchy;
            }

            var sb = RenderSettings.skybox;
            bool sbOurs = sb != null && sb.GetInstanceID() == _skyMatId;
            if (!sbOurs) _gSkyboxMat = sb;

            bool viaMesh = meshLive && _gSkyMeshMat != null;
            Material src = viaMesh ? _gSkyMeshMat : _gSkyboxMat;
            try
            {
                var setting = view != null ? view._currentRoomLightSetting : null;
                var hourSky = setting != null ? setting.SkyboxMaterial : null;
                if (hourSky != null && hourSky.GetInstanceID() != _skyMatId && hourSky.HasProperty("_Tex")) src = hourSky;
            }
            catch { }
            ReadOriginalSky(src, viaMesh ? mesh.transform : null);

            // The dome is a scene object: drawn first (the shader's Background queue) it shaded every pixel of the screen and
            // the room was then drawn over most of it. Drawn after the opaque scene, the depth test leaves only the pixels
            // where sky shows. (Before the blended objects moved into the opaque range at 2460+, which are drawn over it.)
            try { int q = AgyTuning.SkyQueue > 0 ? AgyTuning.SkyQueue : 1000; if (_skyMat.renderQueue != q) _skyMat.renderQueue = q; } catch { }
            bool swap = AgyTuning.UseSky;
            if (mesh != null)
            {
                bool want = swap && viaMesh;
                if (want && !meshOurs) { mesh.sharedMaterial = _skyMat; _skyMeshSwapped = true; }
                else if (!want && meshOurs) { mesh.sharedMaterial = _gSkyMeshMat; _skyMeshSwapped = false; }
            }
            {
                bool want = swap && !viaMesh;
                if (want && !sbOurs) { RenderSettings.skybox = _skyMat; _skyboxSwapped = true; }
                else if (!want && sbOurs) { RenderSettings.skybox = _gSkyboxMat; _skyboxSwapped = false; }
            }
        }

        private static void RestoreSky()
        {
            try
            {
                if (_skyMeshSwapped)
                {
                    var mesh = AgyEnvController.View != null ? AgyEnvController.View._skyBoxMesh : null;
                    if (mesh != null && mesh.sharedMaterial != null && mesh.sharedMaterial.GetInstanceID() == _skyMatId)
                        mesh.sharedMaterial = _gSkyMeshMat;
                }
                if (_skyboxSwapped && RenderSettings.skybox != null && RenderSettings.skybox.GetInstanceID() == _skyMatId)
                    RenderSettings.skybox = _gSkyboxMat;
            }
            catch { }
            _skyMeshSwapped = false;
            _skyboxSwapped = false;
        }

        // ================================================================== Scene Scan: Ocean + Bulbs/Lanterns
        // The game's flat tinted sea sheet (a toon material) that lies over the whole bay.
        private static bool IsGameSeaBase(Material m)
        {
            string mn = m.name ?? "";
            if (!mn.StartsWith("M_Water", StringComparison.OrdinalIgnoreCase)) return false;
            string sn = m.shader != null ? m.shader.name : "";
            return sn.IndexOf("RealToon", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool LooksLikeWideSea(Renderer r)
        {
            var b = r.bounds;
            var s = b.size;
            float horiz = Mathf.Max(s.x, s.z);
            return horiz >= 35f && s.y <= horiz * 0.08f + 0.25f;
        }

        private static bool IsSeaMaterial(Material m)
        {
            if (m == null) return false;
            string mn = m.name ?? "";
            string sn = m.shader != null ? m.shader.name : "";
            if (mn.StartsWith("M_Water", StringComparison.OrdinalIgnoreCase)) return true;
            if (sn.IndexOf("Chambr_Water", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (string.Equals(sn, "Shader Graphs/Water", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsShoreWaveMaterial(Material m)
        {
            if (m == null) return false;
            string sn = m.shader != null ? m.shader.name : "";
            string mn = m.name ?? "";
            return sn.IndexOf("Seawave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   sn.IndexOf("Chambr_Wave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   mn.StartsWith("M_Seawave", StringComparison.OrdinalIgnoreCase);
        }

        private static Color SrgbToLinear(Color c)
        {
            return new Color(
                Mathf.Pow(Mathf.Max(c.r, 0f), 2.2f),
                Mathf.Pow(Mathf.Max(c.g, 0f), 2.2f),
                Mathf.Pow(Mathf.Max(c.b, 0f), 2.2f),
                1f);
        }

        private static Color CalibrateEmitterColor(Color rawCol, bool isHdrLinear, float targetPeak, bool warmIfWhite)
        {
            Color lin = isHdrLinear ? new Color(Mathf.Max(rawCol.r, 0f), Mathf.Max(rawCol.g, 0f), Mathf.Max(rawCol.b, 0f), 1f) : SrgbToLinear(rawCol);
            float peak = Mathf.Max(lin.r, Mathf.Max(lin.g, lin.b));
            if (peak < 0.015f)
                return new Color(1.0f, 0.78f, 0.42f, 1f) * targetPeak;

            // Normalize hue cleanly so dim monitors/lamps illuminate surroundings visibly without clipping white
            Color norm = new Color(lin.r / peak, lin.g / peak, lin.b / peak, 1f);
            float minCh = Mathf.Min(norm.r, Mathf.Min(norm.g, norm.b));
            if (warmIfWhite && minCh > 0.82f)
            {
                // Pure white room fixtures get a subtle cozy tungsten-white tint instead of harsh clinical blue-white
                norm = Color.Lerp(norm, new Color(1.0f, 0.90f, 0.72f, 1f), 0.55f);
            }
            float strength = targetPeak * Mathf.Clamp(Mathf.Pow(peak, 0.25f), 0.78f, 1.28f);
            return new Color(norm.r * strength, norm.g * strength, norm.b * strength, 1f);
        }

        private static bool TryExtractMaterialEmission(Material m, bool strictChangeTex, out Color linearCol, out bool isWarmLampMat, bool allowSelfLit = true)
        {
            linearCol = Color.black;
            isWarmLampMat = false;
            if (m == null) return false;

            string mn = m.name ?? "";
            string sn = m.shader != null ? m.shader.name : "";

            // Exclude non-lamp effects & outlines & volumetric cones (VolumetricLight is collected directly!)
            if (sn.IndexOf("VolumetricLight", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (sn.IndexOf("Outline", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (sn.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (mn.StartsWith("M_Cloud", StringComparison.OrdinalIgnoreCase)) return false;
            if (mn.StartsWith("M_RoomPlaceZone", StringComparison.OrdinalIgnoreCase)) return false;
            if (mn.StartsWith("M_RoomItemOutline", StringComparison.OrdinalIgnoreCase)) return false;

            if (mn.StartsWith("M_Light", StringComparison.OrdinalIgnoreCase) ||
                mn.IndexOf("VIPSpace_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mn.IndexOf("RoomItem_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mn.StartsWith("M_RoomItem_Common_17", StringComparison.OrdinalIgnoreCase) ||
                mn.StartsWith("M_RoomItem_Common_70", StringComparison.OrdinalIgnoreCase) ||
                mn.IndexOf("_Emission", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mn.StartsWith("M_Oillamp", StringComparison.OrdinalIgnoreCase) ||
                mn.StartsWith("M_Sphericallamp", StringComparison.OrdinalIgnoreCase))
            {
                isWarmLampMat = true;
                Color c = new Color(1.36f, 0.88f, 0.42f, 1f);
                try
                {
                    if (m.HasProperty("_EmissionColor"))
                    {
                        var ec = m.GetColor("_EmissionColor");
                        if (Mathf.Max(ec.r, Mathf.Max(ec.g, ec.b)) > 0.12f)
                            c = CalibrateEmitterColor(ec, true, 1.38f, true);
                    }
                    else if (m.HasProperty("_MainColor"))
                    {
                        var mc = m.GetColor("_MainColor");
                        if (Mathf.Max(mc.r, Mathf.Max(mc.g, mc.b)) > 0.12f)
                            c = CalibrateEmitterColor(mc, false, 1.34f, true);
                    }
                }
                catch { }
                linearCol = c;
                return true;
            }

            try
            {
                // 1. Standard URP / Lit / RealToon HDR _EMISSION (true glowing bulbs, lanterns, lamp shades)
                // Note: Do NOT treat RealToon _MainColor > 1.15 as emission — ordinary white furniture in Gogh uses _MainColor > 1.15!
                if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor"))
                {
                    var ec = m.GetColor("_EmissionColor");
                    if (Mathf.Max(ec.r, Mathf.Max(ec.g, ec.b)) > 0.15f)
                    {
                        isWarmLampMat = true;
                        linearCol = CalibrateEmitterColor(ec, true, 1.36f, true);
                        return true;
                    }
                }

                // 2. RealToon Self-Lit (N_F_SL_ON): ONLY for explicit light fixtures / monitors / screens / flames
                if (allowSelfLit && m.IsKeywordEnabled("N_F_SL_ON") && m.HasProperty("_SelfLitIntensity"))
                {
                    float slInt = m.GetFloat("_SelfLitIntensity");
                    if (slInt > 0.15f)
                    {
                        Color sc = m.HasProperty("_SelfLitColor") ? m.GetColor("_SelfLitColor") : Color.white;
                        if (Mathf.Max(sc.r, Mathf.Max(sc.g, sc.b)) < 0.05f && m.HasProperty("_MainColor"))
                            sc = m.GetColor("_MainColor");
                        float pk = Mathf.Max(sc.r, Mathf.Max(sc.g, sc.b)) * slInt;
                        if (pk > 0.15f)
                        {
                            linearCol = CalibrateEmitterColor(sc * slInt, false, 1.24f, false);
                            return true;
                        }
                    }
                }

                // 3. lilToonMulti emission
                if (m.HasProperty("_UseEmission") && m.GetFloat("_UseEmission") > 0.5f && m.HasProperty("_EmissionColor"))
                {
                    var ec = m.GetColor("_EmissionColor");
                    float blend = m.HasProperty("_EmissionBlend") ? Mathf.Clamp01(m.GetFloat("_EmissionBlend")) : 1f;
                    if (Mathf.Max(ec.r, Mathf.Max(ec.g, ec.b)) * blend > 0.15f)
                    {
                        linearCol = CalibrateEmitterColor(ec * blend, true, 1.22f, false);
                        return true;
                    }
                }

                // 4. RealToon _ChangeTex / _ChangeColor: ONLY for explicit SwitchRoomLight lamps
                if (!strictChangeTex && m.HasProperty("_ChangeTex") && m.HasProperty("_ChangeColor"))
                {
                    var ct = m.GetTexture("_ChangeTex");
                    if (ct != null)
                    {
                        var cc = m.GetColor("_ChangeColor");
                        float mx = Mathf.Max(cc.r, Mathf.Max(cc.g, cc.b));
                        float luma = 0.2126f * cc.r + 0.7152f * cc.g + 0.0722f * cc.b;
                        if (mx > 0.20f && luma > 0.10f)
                        {
                            linearCol = CalibrateEmitterColor(cc, false, 1.40f, true);
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool IsRoomItemHierarchy(Transform tr)
        {
            Transform cur = tr;
            for (int depth = 0; depth < 6 && cur != null; depth++)
            {
                string n = cur.name ?? "";
                if (n.StartsWith("P_RoomItem", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("MD_RoomItem", StringComparison.OrdinalIgnoreCase) ||
                    n.IndexOf("RoomItem", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static bool LooksLikeLightOrScreenName(Renderer r)
        {
            string n = (r.name ?? "") + "|" + (r.transform.parent != null ? (r.transform.parent.name ?? "") : "");
            return n.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Lantern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Neon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Monitor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Display", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("TV", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("PC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Chandelier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("0040", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("0281", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("0282", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("0131", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("0121", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsStructuralRoomPart(Transform tr)
        {
            Transform cur = tr;
            for (int depth = 0; depth < 4 && cur != null; depth++)
            {
                string n = cur.name ?? "";
                if (string.Equals(n, "Floor", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "Wall", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "Ceiling", StringComparison.OrdinalIgnoreCase))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        // Furniture shaped like a lamp to which the game gives neither a light nor a switch: it is a lamp all the same.
        private static bool IsUnlitLampItem(string rendererName)
        {
            return rendererName != null && rendererName.IndexOf("RoomItem_02815", StringComparison.OrdinalIgnoreCase) >= 0;   // tripod floor lamp
        }

        private static bool IsLampMatName(string mn)
        {
            if (string.IsNullOrEmpty(mn)) return false;
            return mn.StartsWith("M_Light", StringComparison.OrdinalIgnoreCase) ||
                   mn.IndexOf("RoomItem_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   mn.IndexOf("VIPSpace_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   mn.StartsWith("M_RoomItem_Common_17", StringComparison.OrdinalIgnoreCase) ||
                   mn.StartsWith("M_RoomItem_Common_70", StringComparison.OrdinalIgnoreCase) ||
                   mn.StartsWith("M_Oillamp", StringComparison.OrdinalIgnoreCase) ||
                   mn.StartsWith("M_Sphericallamp", StringComparison.OrdinalIgnoreCase);
        }

        // ---- Lamps by the game's own furniture catalogue (master_room_items.csv): group 4 = ceiling lights (items 400-410),
        //      group 27 = lamps (items 2800-2822). An item of these groups is a lamp whether or not the game gives it a light,
        //      a switch or a glowing material, and whether or not another mod merged its mesh away. Only a lamp its owner
        //      switched off stays dark.
        private static bool IsCatalogueLampId(int id) { return (id >= 400 && id <= 410) || (id >= 2800 && id <= 2822); }
        private static int RoomItemId(string n)
        {
            if (n == null) return -1;
            int i = n.IndexOf("P_RoomItem_", StringComparison.Ordinal);
            if (i < 0) return -1;
            i += 11; int v = 0, d = 0;
            while (i < n.Length && n[i] >= '0' && n[i] <= '9') { v = v * 10 + (n[i] - '0'); i++; d++; }
            return d >= 3 ? v : -1;
        }
        private static bool IsLampItemSwitchedOff(Transform item)
        {
            try
            {
                var sw = item.GetComponent(Il2CppType.Of<SwitchRoomLightBehaviour>())?.TryCast<SwitchRoomLightBehaviour>();
                if (sw == null) return false;
                var dl = sw._lightSwitchDataList;
                if (dl == null || dl.Count == 0) return false;
                bool any = false, anyOn = false;
                for (int d = 0; d < dl.Count; d++)
                {
                    var it = dl[d];
                    if (it == null) continue;
                    Renderer mr = null;
                    try { mr = it._lightMaterial != null ? it._lightMaterial._renderer : null; } catch { }
                    if (mr == null) continue;       // a switch entry with nothing behind it says nothing
                    any = true;
                    if (it._currentIsOn) anyOn = true;
                }
                return any && !anyOn;
            }
            catch { return false; }
        }
        private static int ScanCatalogueLamps()
        {
            int added = 0;
            try
            {
                var root = GameObject.Find("RoomItemsParent");
                if (root == null) return 0;
                var rt = root.transform;
                for (int a = 0; a < rt.childCount; a++)
                {
                    var slot = rt.GetChild(a);
                    if (slot == null || !slot.gameObject.activeInHierarchy) continue;
                    for (int c2 = 0; c2 < slot.childCount; c2++)
                    {
                        var item = slot.GetChild(c2);
                        if (item == null || !item.gameObject.activeInHierarchy) continue;
                        int id = RoomItemId(item.name);
                        if (!IsCatalogueLampId(id)) continue;
                        if (IsLampItemSwitchedOff(item)) continue;
                        Vector3 ip = item.position;
                        Bounds bd = new Bounds(ip, Vector3.zero);
                        bool has = false;
                        var mrs = item.GetComponentsInChildren(Il2CppType.Of<MeshRenderer>(), true);
                        if (mrs != null)
                        {
                            for (int q = 0; q < mrs.Length; q++)
                            {
                                var mr = mrs[q] != null ? mrs[q].TryCast<MeshRenderer>() : null;
                                if (mr == null) continue;
                                var rb = mr.bounds;
                                if (rb.size.sqrMagnitude < 1e-6f || (rb.center - ip).sqrMagnitude > 16f) continue;
                                if (!has) { bd = rb; has = true; } else bd.Encapsulate(rb);
                            }
                        }
                        bool ceil = id <= 410 || id == 2820;
                        bool wall = id == 2806 || id == 2807 || id == 2808 || id == 2810 || id == 2811 || id == 2812 || id == 2818;
                        Vector3 c = bd.center, s = bd.size;
                        Vector3 pos;
                        if (ceil) pos = has ? new Vector3(c.x, bd.min.y - 0.04f, c.z) : ip + Vector3.down * 0.25f;
                        else if (wall) pos = has ? c : ip;
                        else if (!has) pos = ip + Vector3.up * 0.35f;
                        else pos = new Vector3(c.x, s.y < 0.6f ? bd.min.y + s.y * 0.6f : bd.max.y - Mathf.Min(s.y * 0.22f, 0.26f), c.z);
                        AddOrMergeEmitter(new EmitterRec
                        {
                            Label = (ceil ? "C:Ceil" : (wall ? "C:Wall" : "C:Lamp")) + id,
                            WatchGo = item.gameObject,
                            Pos = pos,
                            Dir = Vector3.down,
                            SpotCos = ceil ? 0.14f : -1f,
                            Range = ceil ? 3.8f : 2.8f,
                            LinearCol = CalibrateEmitterColor(new Color(1f, 0.84f, 0.62f, 1f), false, 1.36f, true),
                            FlickerPhase = 0f,
                            Priority = 1.0f,
                            CanSpawnRealLight = false,
                            WarmFlame = false
                        });
                        added++;
                    }
                }
            }
            catch (Exception ex) { Once("scanCatalogue", ex); }
            return added;
        }

        private static void CollectEmitterPoints(Renderer r, List<Vector3> pts, out bool isDownlight, out bool isWarmFlame)
        {
            var b = r.bounds;
            var s = b.size;
            string rn = r.name ?? "";
            string pn = r.transform.parent != null ? (r.transform.parent.name ?? "") : "";
            string combined = rn + "|" + pn;

            float horiz = Mathf.Max(s.x, s.z);
            isDownlight = false;
            isWarmFlame = combined.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          combined.IndexOf("Lantern", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          combined.IndexOf("P_Light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          combined.IndexOf("Chandelier", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          combined.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0;

            // A standing lamp: the light is in its shade, at the top.
            if (IsUnlitLampItem(rn))
            {
                pts.Add(new Vector3(b.center.x, b.max.y - Mathf.Min(s.y * 0.22f, 0.26f), b.center.z));
                return;
            }

            // Fairy-light string / wide light bar: treat each string as ONE single light at its center so it doesn't hog 3 slots!
            if (horiz > 1.35f && s.y < 1.55f)
            {
                float yBulb = b.min.y + Mathf.Min(s.y * 0.35f, 0.28f);
                pts.Add(new Vector3(b.center.x, yBulb, b.center.z));
                isWarmFlame = true;
                return;
            }

            // Hanging single bulb or hanging glass candle cage (tall & narrow -> bulb sits at the BOTTOM!)
            if (s.y > 1.25f && horiz < 0.72f)
            {
                pts.Add(new Vector3(b.center.x, b.min.y + 0.16f, b.center.z));
                return;
            }

            // Ceiling downlight / track spotlight (elevated compact fixture -> bias downward cone below fixture!)
            if (b.center.y > 1.95f && s.y < 0.75f && horiz < 0.95f &&
                (combined.IndexOf("Spot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 combined.IndexOf("Down", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 combined.IndexOf("Rail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 combined.IndexOf("Ceiling", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 b.center.y > 2.35f))
            {
                isDownlight = true;
                pts.Add(new Vector3(b.center.x, b.min.y - 0.04f, b.center.z));
                return;
            }

            // Standing beach lantern / table lamp / monitor / neon pad (place center at lamp core so tabletops & floors catch smooth warm light)
            pts.Add(new Vector3(b.center.x, b.min.y + Mathf.Min(s.y * 0.54f, 0.34f), b.center.z));
        }

        private static void AddOrMergeEmitter(EmitterRec rec)
        {
            // Exclude distant background diorama props (e.g. MD_Busstation at -77m, y=-6.6)
            float maxHoriz = HasSea ? 44f : 26f;
            float horiz2 = rec.Pos.x * rec.Pos.x + rec.Pos.z * rec.Pos.z;
            if (horiz2 > maxHoriz * maxHoriz) return;
            if (!HasSea && rec.Pos.y < FloorY - 2.5f) return;

            const float mergeDist2 = 0.38f * 0.38f;
            for (int i = 0; i < EmT.Count; i++)
            {
                var ex = EmT[i];
                if ((ex.Pos - rec.Pos).sqrMagnitude < mergeDist2)
                {
                    if (rec.Priority > ex.Priority)
                    {
                        ex.Label = rec.Label ?? ex.Label;
                        ex.Pos = rec.Pos;
                        ex.Dir = rec.Dir;
                        ex.SpotCos = rec.SpotCos;
                        ex.Priority = rec.Priority;
                        ex.WatchRenderer = rec.WatchRenderer ?? ex.WatchRenderer;
                        ex.WatchGo = rec.WatchGo ?? ex.WatchGo;
                    }
                    ex.Range = Mathf.Max(ex.Range, rec.Range);
                    ex.LinearCol = Color.Lerp(ex.LinearCol, rec.LinearCol, rec.Priority >= ex.Priority ? 0.65f : 0.35f);
                    ex.CanSpawnRealLight |= rec.CanSpawnRealLight;
                    return;
                }
            }
            EmT.Add(rec);
        }

        private static void TrackBulbMat(Material m, bool useWarmFallback)
        {
            if (m == null) return;
            try
            {
                int mid = m.GetInstanceID();
                if (_bulbMats.ContainsKey(mid)) return;
                bool hasE = m.HasProperty("_EmissionColor"), hasM = m.HasProperty("_MainColor");
                if (!hasE && !hasM) return;
                _bulbMats[mid] = new BulbMatRec
                {
                    Mat = m,
                    HasEmission = hasE,
                    HasMain = hasM,
                    OrigEmission = hasE ? m.GetColor("_EmissionColor") : Color.black,
                    OrigMain = hasM ? m.GetColor("_MainColor") : Color.white,
                    OrigKeyword = hasE && m.IsKeywordEnabled("_EMISSION"),
                    UseWarmFallback = useWarmFallback
                };
            }
            catch { }
        }

        private static bool CheckAnyTerrain()
        {
            if (!_terrainTypeTried)
            {
                _terrainTypeTried = true;
                try { _terrainType = Il2CppSystem.Type.GetType("UnityEngine.Terrain, UnityEngine.TerrainModule"); } catch { }
            }
            if (_terrainType == null) return false;
            var all = UnityEngine.Object.FindObjectsByType(_terrainType, FindObjectsSortMode.None);
            return all != null && all.Length > 0;
        }

        private static bool _lastUseWater = true, _lastUseBulbs = true;

        private static void TickScene(float now)
        {
            if (AgyTuning.UseWater != _lastUseWater)
            {
                _lastUseWater = AgyTuning.UseWater;
                if (!AgyTuning.UseWater) RestoreWater();
                else _nextScan = 0f;
            }
            if (AgyTuning.UseBulbs != _lastUseBulbs)
            {
                _lastUseBulbs = AgyTuning.UseBulbs;
                if (!AgyTuning.UseBulbs) { ClearSpawnedLights(); RestoreBulbMats(); }
                else _nextScan = 0f;
            }

            if (now >= _nextScan)
            {
                _scanCount++;
                _nextScan = now + (_scanCount <= 3 ? 1.5f : 5.0f);
                // After the first scans the whole-room walk only runs when something could have changed: a lamp was
                // switched or placed (hooked below), the set of drawn objects changed (items added or removed, the time of
                // day swapping its object groups, another mod merging meshes), or 30 s went by. Same lamps, same lights.
                bool due = _scanCount <= 3 || _scanForced || now >= _nextForcedScan || SceneSignatureChanged();
                if (due && _scanIter == null) { _scanIter = ScanSceneSteps(); _scanForced = false; _nextForcedScan = now + 30f; }
            }

            UpdateOceanObject();
        }

        private static int _volAdded;
        private static IEnumerator<bool> ScanVolumetricLightsSteps()
        {
            _volAdded = 0;
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> vls = null;
            try { vls = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<VolumetricLight>(), FindObjectsSortMode.None); } catch (Exception ex) { Once("scanVol", ex); }
            for (int i = 0; vls != null && i < vls.Length; i++)
            {
                if (ScanBudgetHit) yield return true;
                try { VolLightItem(vls[i], i); } catch (Exception ex) { Once("scanVol", ex); }
            }
        }

        private static void VolLightItem(UnityEngine.Object vo, int i)
        {

                    var vl = vo != null ? vo.TryCast<VolumetricLight>() : null;
                    if (vl == null || !vl.enabled || !vl.gameObject.activeInHierarchy) return;
                    if (vl.meshRenderer != null && !vl.meshRenderer.enabled) return;
                    if (vl.brightness <= 0.01f) return;

                    var lc = vl.lightComp;
                    Color rawCol = lc != null ? lc.color : Color.white;
                    Color med = vl.mediumAlbedo;
                    if (Mathf.Max(med.r, Mathf.Max(med.g, med.b)) > 0.05f)
                        rawCol = new Color(rawCol.r * med.r, rawCol.g * med.g, rawCol.b * med.b, 1f);

                    Color linCol = CalibrateEmitterColor(rawCol, false, 1.38f, true);
                    bool isSpot = vl.generatedType == LightType.Spot || (lc != null && lc.type == LightType.Spot);
                    float rawRange = Mathf.Max(vl.customRange, Mathf.Max(vl.generatedRange, lc != null ? lc.range : 4.8f));
                    float range = Mathf.Clamp(rawRange * 1.25f, 4.2f, 9.0f);

                    Vector3 dir = isSpot ? vl.transform.forward.normalized : Vector3.down;
                    float spotDeg = lc != null && lc.spotAngle > 1f ? lc.spotAngle : (vl.generatedSpotAngle > 1f ? vl.generatedSpotAngle : 60f);
                    float spotCos = isSpot ? Mathf.Cos(Mathf.Clamp(spotDeg * 0.56f, 22f, 76f) * Mathf.Deg2Rad) : -1f;

                    AddOrMergeEmitter(new EmitterRec
                    {
                        Label = "V:" + vl.name,
                        WatchRenderer = vl.meshRenderer,
                        WatchGo = vl.gameObject,
                        Pos = vl.transform.position,
                        Dir = dir,
                        SpotCos = spotCos,
                        Range = range,
                        LinearCol = linCol * 1.12f,
                        FlickerPhase = 0f, // steady architectural/fixture light
                        Priority = 1.65f,
                        CanSpawnRealLight = false, // Reused directly via vl.lightComp below!
                        WarmFlame = false
                    });
                    if (lc != null && !lc.enabled && (lc.type == LightType.Point || lc.type == LightType.Spot) && lc.range < 14.0f)
                        RegisterReusedLight(lc, "V:" + vl.name, vl.gameObject, 1.65f);
                    _volAdded++;
                        }

        private static void MarkSubtreeOff(GameObject go)
        {
            if (go == null) return;
            try
            {
                var mrs = go.GetComponentsInChildren(Il2CppType.Of<MeshRenderer>(), true);
                if (mrs == null) return;
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null) SwT.Add(mrs[i].GetInstanceID());
                }
            }
            catch { }
        }

        // (one lamp switch at a time, so the scan can stop between them when its frame budget is used up)
        private static int _swAdded;
        private static IEnumerator<bool> ScanSwitchableLampsSteps(List<Vector3> tmpPts)
        {
            _swAdded = 0;
            _seenSwitches.Clear(); _seenEnvSwitches.Clear();
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<UnityEngine.Object> sws = null, envs = null;
            try { sws = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<SwitchRoomLightBehaviour>(), FindObjectsSortMode.None); } catch (Exception ex) { Once("scanSwRoomLight", ex); }
            for (int i = 0; sws != null && i < sws.Length; i++)
            {
                if (ScanBudgetHit) yield return true;
                try { var swb = sws[i] != null ? sws[i].TryCast<SwitchRoomLightBehaviour>() : null; if (swb != null) _seenSwitches.Add(swb); SwitchLampItem(sws[i], i, tmpPts); } catch (Exception ex) { Once("scanSwRoomLight", ex); }
            }
            try { envs = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<SwitchRoomLightingBehaviour>(), FindObjectsSortMode.None); } catch (Exception ex) { Once("scanSwEnvLight", ex); }
            for (int i = 0; envs != null && i < envs.Length; i++)
            {
                if (ScanBudgetHit) yield return true;
                try { var swe = envs[i] != null ? envs[i].TryCast<SwitchRoomLightingBehaviour>() : null; if (swe != null) _seenEnvSwitches.Add(swe); SwitchEnvItem(envs[i], i, tmpPts); } catch (Exception ex) { Once("scanSwEnvLight", ex); }
            }
        }

        private static void SwitchLampItem(UnityEngine.Object o, int i, List<Vector3> tmpPts)
        {

                        var sw = o != null ? o.TryCast<SwitchRoomLightBehaviour>() : null;
                        if (sw == null || !sw.gameObject.activeInHierarchy) return;

                        var dataList = sw._lightSwitchDataList;
                        if (dataList != null)
                        {
                            for (int d = 0; d < dataList.Count; d++)
                            {
                                var item = dataList[d];
                                if (item == null) continue;
                                Renderer mr = item._lightMaterial != null ? item._lightMaterial._renderer : null;
                                bool isOn = item._currentIsOn;
                                if (!isOn && mr != null)
                                {
                                    // Fallback if prefab initialized ON without invoking Switch(), or uses runtime emissive/HDR material instance
                                    try
                                    {
                                        var curMats = mr.sharedMaterials;
                                        if (curMats != null)
                                        {
                                            int onId = item._onMaterial != null ? item._onMaterial.GetInstanceID() : 0;
                                            int locOnId = item._localOnMaterial != null ? item._localOnMaterial.GetInstanceID() : 0;
                                            int offId = item._offMaterial != null ? item._offMaterial.GetInstanceID() : 0;
                                            for (int k = 0; k < curMats.Length; k++)
                                            {
                                                var cm = curMats[k];
                                                if (cm == null) continue;
                                                int cid = cm.GetInstanceID();
                                                if ((onId != offId || locOnId != 0) && ((onId != 0 && cid == onId) || (locOnId != 0 && cid == locOnId)))
                                                {
                                                    isOn = true;
                                                    break;
                                                }
                                                if (TryExtractMaterialEmission(cm, true, out _, out _))
                                                {
                                                    isOn = true;
                                                    break;
                                                }
                                            }
                                        }
                                    }
                                    catch { }
                                }
                                if (!isOn)
                                {
                                    if (mr != null) SwT.Add(mr.GetInstanceID());
                                    continue;
                                }
                                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                                var sz = mr.bounds.size;
                                if (sz.magnitude < 0.005f || sz.magnitude > 7.5f) continue;

                                Color col = new Color(1.42f, 1.02f, 0.56f, 1f);
                                bool gotCol = false;
                                var occ = item._onMaterialColorChange;
                                if (Mathf.Max(occ.r, Mathf.Max(occ.g, occ.b)) > 0.12f)
                                {
                                    col = CalibrateEmitterColor(occ, false, 1.44f, true);
                                    gotCol = true;
                                }
                                if (!gotCol)
                                {
                                    var mats = mr.sharedMaterials;
                                    if (mats != null)
                                    {
                                        for (int k = 0; k < mats.Length; k++)
                                        {
                                            if (TryExtractMaterialEmission(mats[k], false, out var mc, out bool warm))
                                            {
                                                col = mc;
                                                gotCol = true;
                                                if (warm) TrackBulbMat(mats[k], true);
                                                break;
                                            }
                                        }
                                    }
                                }

                                tmpPts.Clear();
                                CollectEmitterPoints(mr, tmpPts, out bool isDownlight, out bool isWarmFlame);
                                for (int p = 0; p < tmpPts.Count; p++)
                                {
                                    AddOrMergeEmitter(new EmitterRec
                                    {
                                        Label = "S:" + mr.name,
                                        WatchRenderer = mr,
                                        WatchGo = mr.gameObject,
                                        Pos = tmpPts[p],
                                        Dir = Vector3.down,
                                        SpotCos = isDownlight ? 0.14f : -1f, // wide cozy downward pool for ceiling downlights
                                        Range = isDownlight ? 7.2f : 6.4f,
                                        LinearCol = col,
                                        FlickerPhase = isWarmFlame ? ((i * 1.73f + p * 0.91f) + 0.5f) : 0f,
                                        Priority = 1.48f,
                                        CanSpawnRealLight = true,
                                        WarmFlame = isWarmFlame
                                    });
                                    _swAdded++;
                                }
                            }
                        }

                        var actList = sw._lightSwitchActivationObjectList;
                        if (actList != null)
                        {
                            for (int a = 0; a < actList.Count; a++)
                            {
                                var go = actList[a];
                                if (go == null) continue;
                                if (!go.activeInHierarchy) { MarkSubtreeOff(go); continue; }
                                // Skip objects that already have a VolumetricLight (Source 1 collects them with exact cone data)
                                if (go.GetComponent(Il2CppType.Of<VolumetricLight>()) != null) continue;

                                var mrs = go.GetComponentsInChildren(Il2CppType.Of<MeshRenderer>(), false);
                                if (mrs == null || mrs.Length == 0)
                                {
                                    // Activation object is active (e.g. flame particle / light holder without MeshRenderer): emit light even when _lightSwitchDataList is empty!
                                    string gn = go.name ?? "";
                                    bool isFire = gn.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  gn.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  gn.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0;
                                    AddOrMergeEmitter(new EmitterRec
                                    {
                                        Label = "SA:" + gn,
                                        WatchGo = go,
                                        Pos = go.transform.position + Vector3.up * 0.08f,
                                        Dir = Vector3.down,
                                        SpotCos = -1f,
                                        Range = isFire ? 6.8f : 5.6f,
                                        LinearCol = isFire ? new Color(1.65f, 0.82f, 0.28f, 1f) : new Color(1.36f, 0.98f, 0.56f, 1f),
                                        FlickerPhase = isFire ? (i * 1.91f + a + 0.5f) : 0f,
                                        Priority = 1.36f,
                                        CanSpawnRealLight = true,
                                        WarmFlame = isFire
                                    });
                                    _swAdded++;
                                    continue;
                                }

                                for (int mIdx = 0; mIdx < mrs.Length; mIdx++)
                                {
                                    var mr = mrs[mIdx] != null ? mrs[mIdx].TryCast<MeshRenderer>() : null;
                                    if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                                    if (mr.gameObject.GetComponent(Il2CppType.Of<VolumetricLight>()) != null) continue;
                                    var sz = mr.bounds.size;
                                    if (sz.magnitude < 0.005f || sz.magnitude > 7.5f) continue;

                                    Color col = new Color(1.30f, 0.92f, 0.52f, 1f);
                                    var mats = mr.sharedMaterials;
                                    if (mats != null)
                                    {
                                        for (int k = 0; k < mats.Length; k++)
                                        {
                                            if (TryExtractMaterialEmission(mats[k], false, out var mc, out bool warm))
                                            {
                                                col = mc;
                                                TrackBulbMat(mats[k], warm);
                                                break;
                                            }
                                        }
                                    }
                                    tmpPts.Clear();
                                    CollectEmitterPoints(mr, tmpPts, out bool isDownlight, out bool isWarmFlame);
                                    for (int p = 0; p < tmpPts.Count; p++)
                                    {
                                        AddOrMergeEmitter(new EmitterRec
                                        {
                                            Label = "SA:" + mr.name,
                                            WatchRenderer = mr,
                                            WatchGo = go,
                                            Pos = tmpPts[p],
                                            Dir = Vector3.down,
                                            SpotCos = isDownlight ? 0.14f : -1f,
                                            Range = isDownlight ? 6.6f : 6.0f,
                                            LinearCol = col,
                                            FlickerPhase = isWarmFlame ? ((i * 2.11f + p) + 0.5f) : 0f,
                                            Priority = 1.40f,
                                            CanSpawnRealLight = true,
                                            WarmFlame = isWarmFlame
                                        });
                                        _swAdded++;
                                    }
                                }
                            }
                        }
                            }

        private static void SwitchEnvItem(UnityEngine.Object o, int i, List<Vector3> tmpPts)
        {

                        var sw = o != null ? o.TryCast<SwitchRoomLightingBehaviour>() : null;
                        if (sw == null) return;
                        if (sw._offLightGameObject != null) MarkSubtreeOff(sw._offLightGameObject);
                        var onGo = sw._onLightGameObject;
                        if (onGo == null || !onGo.activeInHierarchy) return;

                        var mrs = onGo.GetComponentsInChildren(Il2CppType.Of<MeshRenderer>(), false);
                        if (mrs == null) return;
                        for (int mIdx = 0; mIdx < mrs.Length; mIdx++)
                        {
                            var mr = mrs[mIdx] != null ? mrs[mIdx].TryCast<MeshRenderer>() : null;
                            if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                            if (mr.gameObject.GetComponent(Il2CppType.Of<VolumetricLight>()) != null) continue;
                            var sz = mr.bounds.size;
                            if (sz.magnitude < 0.005f || sz.magnitude > 7.5f) continue;

                            Color col = new Color(1.30f, 0.90f, 0.48f, 1f);
                            var mats = mr.sharedMaterials;
                            if (mats != null)
                            {
                                for (int k = 0; k < mats.Length; k++)
                                {
                                    if (TryExtractMaterialEmission(mats[k], false, out var mc, out bool warm))
                                    {
                                        col = mc;
                                        TrackBulbMat(mats[k], warm);
                                        break;
                                    }
                                }
                            }
                            tmpPts.Clear();
                            CollectEmitterPoints(mr, tmpPts, out bool isDownlight, out bool isWarmFlame);
                            for (int p = 0; p < tmpPts.Count; p++)
                            {
                                AddOrMergeEmitter(new EmitterRec
                                {
                                    Label = "E:" + mr.name,
                                    WatchRenderer = mr,
                                    WatchGo = onGo,
                                    Pos = tmpPts[p],
                                    Dir = Vector3.down,
                                    SpotCos = isDownlight ? 0.14f : -1f,
                                    Range = isDownlight ? 6.6f : 6.2f,
                                    LinearCol = col,
                                    FlickerPhase = isWarmFlame ? ((i * 1.91f + p) + 0.5f) : 0f,
                                    Priority = 1.42f,
                                    CanSpawnRealLight = true,
                                    WarmFlame = isWarmFlame
                                });
                                _swAdded++;
                            }
                        }
                            }

        private static int ScanFlameParticles()
        {
            int added = 0;
            try
            {
                var pss = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<ParticleSystem>(), FindObjectsSortMode.None);
                if (pss == null) return 0;
                for (int i = 0; i < pss.Length; i++)
                {
                    var ps = pss[i] != null ? pss[i].TryCast<ParticleSystem>() : null;
                    if (ps == null || !ps.gameObject.activeInHierarchy) continue;
                    string n = ps.name ?? "";
                    string pn = ps.transform.parent != null ? (ps.transform.parent.name ?? "") : "";
                    bool isCampfire = n.IndexOf("FireMains", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      pn.IndexOf("Campfire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                      pn.IndexOf("Fireplace", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isCandle = string.Equals(n, "candle", StringComparison.OrdinalIgnoreCase) ||
                                    pn.IndexOf("PT_Flame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    n.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isCampfire && !isCandle) continue;

                    AddOrMergeEmitter(new EmitterRec
                    {
                        Label = (isCampfire ? "F:Fire:" : "F:Candle:") + (pn.Length > 0 ? pn : n),
                        WatchGo = ps.gameObject,
                        Pos = ps.transform.position + Vector3.up * (isCampfire ? 0.24f : 0.06f),
                        Dir = Vector3.down,
                        SpotCos = -1f,
                        Range = isCampfire ? 7.8f : 4.8f,
                        LinearCol = isCampfire ? new Color(1.75f, 0.78f, 0.24f, 1f) : new Color(1.48f, 0.88f, 0.36f, 1f),
                        FlickerPhase = (i * 1.67f) + 0.7f,
                        Priority = isCampfire ? 1.70f : 1.35f,
                        CanSpawnRealLight = true,
                        WarmFlame = true
                    });
                    added++;
                }
            }
            catch (Exception ex) { Once("scanFlame", ex); }
            return added;
        }

        private static bool IsAncestorSwitchedOff(Transform tr)
        {
            // Check if owning RoomItem has a SwitchRoomLightBehaviour whose light is switched OFF
            Transform cur = tr;
            for (int depth = 0; depth < 5 && cur != null; depth++)
            {
                try
                {
                    var sw = cur.GetComponent(Il2CppType.Of<SwitchRoomLightBehaviour>())?.TryCast<SwitchRoomLightBehaviour>();
                    if (sw != null)
                    {
                        var dl = sw._lightSwitchDataList;
                        if (dl != null && dl.Count > 0)
                        {
                            bool anyOn = false;
                            for (int d = 0; d < dl.Count; d++)
                                if (dl[d] != null && dl[d]._currentIsOn) { anyOn = true; break; }
                            if (!anyOn) return true;
                        }
                        return false;
                    }
                }
                catch { }
                cur = cur.parent;
            }
            return false;
        }

        private static int ScanLocalGameLights()
        {
            int added = 0;
            try
            {
                // Include inactive child Light GameObjects (e.g. P_RoomItem_02800/02801/02809/02816 Spot Light has act=False!)
                // while strictly requiring the owning parent furniture item to be active & not switched OFF!
                var ls = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Light>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (ls == null) return 0;
                for (int i = 0; i < ls.Length; i++)
                {
                    var l = ls[i] != null ? ls[i].TryCast<Light>() : null;
                    if (l == null) continue;
                    int lid = l.GetInstanceID();
                    // (a furniture lamp's own switched-off light that was taken over on an earlier scan is ours already, but it must be
                    //  listed again on every scan: skipped here, a lantern lit its surroundings only until the next rescan)
                    bool ldKnown = _reusedLights.ContainsKey(lid);
                    if (_managedLightIds.Contains(lid) && !ldKnown) continue;
                    if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                    if (l.range >= 14.0f) continue;
                    string ln = l.gameObject.name ?? "";
                    if (ln.StartsWith("AGY_", StringComparison.Ordinal)) continue;
                    // Never treat Gogh's room-wide ambient floodlights (Room_Light, Point Light_Floor) as local lamp emitters!
                    if (string.Equals(ln, "Point Light_Floor", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(ln, "Room_Light", StringComparison.OrdinalIgnoreCase)) continue;

                    bool goActive = l.gameObject.activeInHierarchy;
                    Transform parent = l.transform.parent;
                    bool parentActive = parent != null && parent.gameObject.activeInHierarchy;

                    // If inactive, ONLY allow direct child Light of an ACTIVE, ON room furniture item (skip hidden Day/Sunset trees & OFF lamps!)
                    if (!goActive)
                    {
                        if (!parentActive) continue;
                        if (IsAncestorSwitchedOff(parent)) continue;
                    }
                    else if (ldKnown && l.enabled) continue;   // switched on by us: already listed by its own source

                    // Disabled artist-placed prefab lights (e.g. P_RoomItem_02800..02822): reuse directly with Approach A!
                    if (!goActive || !l.enabled)
                    {
                        if (l.intensity > 0.05f)
                        {
                            GameObject watch = parentActive ? parent.gameObject : l.gameObject;
                            string pn = parent != null ? parent.name : l.name;
                            if (!ldKnown) RegisterReusedLight(l, "P:" + pn, watch, 1.60f);
                            bool isSp = l.type == LightType.Spot;
                            AddOrMergeEmitter(new EmitterRec
                            {
                                Label = "LD:" + pn,
                                WatchGo = watch,
                                Pos = l.transform.position,
                                Dir = isSp ? l.transform.forward.normalized : Vector3.down,
                                SpotCos = isSp ? Mathf.Cos(Mathf.Clamp(l.spotAngle * 0.56f, 22f, 76f) * Mathf.Deg2Rad) : -1f,
                                Range = isSp ? Mathf.Clamp(l.range, 2.8f, 4.8f) : Mathf.Clamp(Mathf.Max(l.range * 1.4f, 4.0f), 2.8f, 4.6f),
                                LinearCol = CalibrateEmitterColor(l.color, false, 1.32f, true),
                                FlickerPhase = 0f,
                                Priority = 1.60f,
                                CanSpawnRealLight = false,
                                WarmFlame = false
                            });
                            added++;
                        }
                        continue;
                    }

                    if (l.intensity <= 0.05f) continue;

                    bool isSpot = l.type == LightType.Spot;
                    Color col = CalibrateEmitterColor(l.color, false, 1.36f, true);
                    float range = Mathf.Clamp(l.range * 1.35f, 3.2f, 6.0f);
                    float spotCos = isSpot ? Mathf.Cos(Mathf.Clamp(l.spotAngle * 0.56f, 22f, 76f) * Mathf.Deg2Rad) : -1f;

                    AddOrMergeEmitter(new EmitterRec
                    {
                        Label = "L:" + l.name,
                        WatchGo = l.gameObject,
                        Pos = l.transform.position,
                        Dir = isSpot ? l.transform.forward.normalized : Vector3.down,
                        SpotCos = spotCos,
                        Range = range,
                        LinearCol = col,
                        FlickerPhase = 0f,
                        Priority = 1.55f,
                        CanSpawnRealLight = false, // Already has an active Unity Light!
                        WarmFlame = false
                    });
                    added++;
                }
            }
            catch (Exception ex) { Once("scanLocalLight", ex); }
            return added;
        }

        private static IEnumerator<bool> ScanSceneSteps()
        {
            _hasTerrain = CheckAnyTerrain();
            bool promote = AgyTuning.PromoteCutouts && AgyTuning.UseAtmo && _atmoMat != null;
            if (!promote && _promoted.Count > 0) RestorePromoted();
            bool hideDomes = AgyTuning.UseSky && _skyMat != null;
            if (!hideDomes && _domes.Count > 0) RestoreDomes();
            bool ownRain = AgyTuning.UseAtmo && _atmoMat != null;
            if (!ownRain && _rainPs.Count > 0) RestoreRainParticles();
            bool hideMet = hideDomes && AgyPresets.Current.Rain > 0.5f;
            if (!hideMet && _metPs.Count > 0) RestoreMeteors();
            if (!hideDomes && _aurPs.Count > 0) RestoreAurora();
            if (ownRain || hideMet || hideDomes) { try { HideGameRainParticles(ownRain, hideMet, hideDomes); } catch (Exception ex) { Once("rainps", ex); } }

            _emTarget = new List<EmitterRec>();
            _swTarget = new HashSet<int>();
            PruneDeadReusedLights();
            var tmpPts = new List<Vector3>(4);

            // Priority Sources 1-5: VolumetricLights + SwitchRoomLight/Lighting + Flame Particles + Local/Disabled Prefab Lights
            yield return true;
            { var vIt = ScanVolumetricLightsSteps(); while (vIt.MoveNext()) yield return true; }
            int volCount = _volAdded;
            yield return true;
            { var swIt = ScanSwitchableLampsSteps(tmpPts); while (swIt.MoveNext()) yield return true; }
            int swCount = _swAdded;
            yield return true;
            int flameCount = ScanFlameParticles();
            yield return true;
            int localLightCount = ScanLocalGameLights();
            yield return true;
            ScanCatalogueLamps();
            yield return true;

            var all = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<MeshRenderer>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all == null) { AbortScan(); yield break; }

            bool foundActiveSea = false;
            bool foundCeiling = false;
            bool foundFloor = false;
            float detectedFloorY = 0f;
            float vanillaSeaY = -0.01f;
            float foundSeaY = SeaLevel;
            Vector3 foundSeaCenter = _seaCenter;
            int matEmitCount = 0;

            for (int i = 0; i < all.Length; i++)
            {
                if (ScanBudgetHit) yield return true;
                var o = all[i];
                if (o == null || !o) continue; // (destroyed since the scan began)
                var r = o.TryCast<MeshRenderer>();
                if (r == null) continue;
                int id = r.GetInstanceID();
                if (_oceanMr != null && id == _oceanMr.GetInstanceID()) continue;

                // Detect real indoor room ceiling & primary floor height (ignoring dummy 0-size placeholders!)
                if (r.enabled && r.gameObject.activeInHierarchy)
                {
                    var tr = r.transform;
                    var p1 = tr.parent;
                    var p2 = p1 != null ? p1.parent : null;
                    if (!foundCeiling &&
                        ((p1 != null && string.Equals(p1.name, "Ceiling", StringComparison.OrdinalIgnoreCase)) ||
                         (p2 != null && string.Equals(p2.name, "Ceiling", StringComparison.OrdinalIgnoreCase))))
                    {
                        var sz = r.bounds.size;
                        if (Mathf.Max(sz.x, sz.z) > 1.5f) foundCeiling = true;
                    }
                    if (r.gameObject.layer == 17 ||
                        (p1 != null && string.Equals(p1.name, "Floor", StringComparison.OrdinalIgnoreCase)))
                    {
                        var b = r.bounds;
                        if (Mathf.Max(b.size.x, b.size.z) > 1.5f && b.size.y < 1.2f)
                        {
                            float topY = b.max.y;
                            if (!foundFloor || Mathf.Abs(topY) < Mathf.Abs(detectedFloorY))
                            {
                                detectedFloorY = topY;
                                foundFloor = true;
                            }
                        }
                    }
                }

                if (hideDomes && r.gameObject.activeInHierarchy && (r.enabled || _domes.ContainsKey(id)) && IsGameCloud(r))
                {
                    try
                    {
                        if (!_domes.ContainsKey(id)) _domes[id] = new KeyValuePair<MeshRenderer, int>(r, -1);
                        if (r.enabled) r.enabled = false;
                    }
                    catch (Exception ex) { Once("gcloud", ex); }
                    continue;
                }
                if (hideDomes && r.gameObject.activeInHierarchy && (r.enabled || _domes.ContainsKey(id)) && IsRainDome(r))
                {
                    try
                    {
                        if (!_domes.ContainsKey(id))
                            _domes[id] = new KeyValuePair<MeshRenderer, int>(r, r.shadowCastingMode == ShadowCastingMode.Off ? -1 : (int)r.shadowCastingMode);
                        if (_domes[id].Value < 0) { if (r.enabled) r.enabled = false; }
                        else if (r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                    catch (Exception ex) { Once("dome", ex); }
                    continue;
                }

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool isSea = false, isWave = false, isEmit = false, isWarmLampMat = false;
                Color emitCol = Color.black;
                Material bulbMatToBoost = null;

                string rn = r.name ?? "";
                bool isOptBatch = rn.StartsWith("GoghOpt_", StringComparison.OrdinalIgnoreCase);
                bool isRoomItem = !isOptBatch && IsRoomItemHierarchy(r.transform);
                bool allowSelfLit = !isOptBatch && LooksLikeLightOrScreenName(r);

                for (int k = 0; k < mats.Length; k++)
                {
                    var m = mats[k];
                    if (m == null) continue;
                    if (promote) { try { TryPromote(m); TryPromoteSticker(r, m); } catch (Exception ex) { Once("promote", ex); } }
                    // (a lamp's bulb keeps its material when another mod merges the furniture meshes: it must glow there too)
                    if (isOptBatch) { try { if (IsLampMatName(m.name)) TrackBulbMat(m, true); } catch { } }
                    if (IsSeaMaterial(m)) isSea = true;
                    else if (IsShoreWaveMaterial(m)) isWave = true;
                    else if (IsGameSeaBase(m) && r.bounds.size.x > 100f && r.bounds.size.y < 2f) isWave = true;
                    else if (!isEmit && !isOptBatch && r.enabled && r.gameObject.activeInHierarchy && !SwT.Contains(id))
                    {
                        int layer = r.gameObject.layer;
                        // Skip UI (5), PlaceZone (7), Avatar/Buddy/SnapAvatar (10, 14, 18)
                        if (layer != 5 && layer != 7 && layer != 10 && layer != 14 && layer != 18)
                        {
                            if (TryExtractMaterialEmission(m, true, out var mc, out bool warm, allowSelfLit))
                            {
                                isEmit = true;
                                emitCol = mc;
                                isWarmLampMat = warm;
                                if (warm || m.IsKeywordEnabled("_EMISSION")) bulbMatToBoost = m;
                            }
                        }
                    }
                }
                if (!isEmit && isRoomItem && !isSea && !isWave && r.enabled && r.gameObject.activeInHierarchy && IsUnlitLampItem(rn))
                {
                    // its light takes the colour of its shade: the brightest, most coloured material of the item
                    Color best = new Color(1f, 0.72f, 0.40f, 1f); float bestS = 0f;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        var m = mats[k];
                        if (m == null) continue;
                        try
                        {
                            Color c = m.HasProperty("_MainColor") ? m.GetColor("_MainColor") : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.black);
                            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                            if (mx < 0.05f) continue;
                            float sc = mx * (0.3f + (mx - Mathf.Min(c.r, Mathf.Min(c.g, c.b))) / mx);
                            if (sc > bestS) { bestS = sc; best = new Color(c.r / mx, c.g / mx, c.b / mx, 1f); }
                        }
                        catch { }
                    }
                    isEmit = true;
                    emitCol = CalibrateEmitterColor(best, false, 1.36f, true);
                }

                if (isSea && LooksLikeWideSea(r))
                {
                    if (!_hiddenSeas.ContainsKey(id)) _hiddenSeas[id] = r;
                    if (r.gameObject.activeInHierarchy)
                    {
                        foundActiveSea = true;
                        vanillaSeaY = r.bounds.center.y;
                        // Place mean water level 9cm below vanilla plane so TideAmp=6.2cm rolls 1-2m dynamically up the slope without ever flooding y=0!
                        foundSeaY = vanillaSeaY - 0.090f;
                        foundSeaCenter = new Vector3(r.bounds.center.x, 0f, r.bounds.center.z);
                    }
                    if (AgyTuning.UseWater && _waterMat != null && _oceanMesh != null && r.enabled)
                        r.enabled = false;
                    continue;
                }

                if (isWave)
                {
                    if (!_hiddenWaves.ContainsKey(id)) _hiddenWaves[id] = r;
                    if (AgyTuning.UseWater && _waterMat != null && _oceanMesh != null && r.enabled)
                        r.enabled = false;
                    continue;
                }

                // Source 4: Generic active glowing meshes — restrict to player/room furniture items (or nearby warm beach lanterns <= 12m)
                // so distant background diorama props (P_Light at -19m, P_Chandelier at -16m, MD_Busstation at -77m) never become lamps!
                bool isCandleCage = !isOptBatch && isRoomItem && rn.StartsWith("P_Candle_03", StringComparison.OrdinalIgnoreCase);
                if ((isEmit || isCandleCage) && !isOptBatch && r.enabled && r.gameObject.activeInHierarchy && !SwT.Contains(id))
                {
                    if (!isWarmLampMat && !isCandleCage && IsStructuralRoomPart(r.transform)) continue;
                    var bc = r.bounds.center;
                    float horizDist2 = bc.x * bc.x + bc.z * bc.z;
                    float warmMaxDist = HasSea ? 16.0f : 12.0f;
                    if (!isRoomItem && !(isWarmLampMat && horizDist2 <= warmMaxDist * warmMaxDist)) continue;

                    var sz = r.bounds.size;
                    if (sz.magnitude > 0.005f && sz.magnitude < 7.5f)
                    {
                        if (!isEmit && isCandleCage)
                        {
                            emitCol = new Color(1.32f, 0.78f, 0.32f, 1f);
                            isWarmLampMat = true;
                        }

                        tmpPts.Clear();
                        CollectEmitterPoints(r, tmpPts, out bool isDownlight, out bool isWarmFlame);
                        bool isBeachLantern = rn.IndexOf("P_Light", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isChandelier = rn.IndexOf("Chandelier", StringComparison.OrdinalIgnoreCase) >= 0;
                        float range = isBeachLantern ? 8.2f : (isChandelier ? 6.8f : (isDownlight ? 6.2f : 5.2f));
                        bool spawnReal = isWarmLampMat || isCandleCage || isBeachLantern || isChandelier || isDownlight;

                        for (int p = 0; p < tmpPts.Count; p++)
                        {
                            AddOrMergeEmitter(new EmitterRec
                            {
                                Label = "M:" + rn,
                                WatchRenderer = r,
                                WatchGo = r.gameObject,
                                Pos = tmpPts[p],
                                Dir = Vector3.down,
                                SpotCos = isDownlight ? 0.14f : -1f,
                                Range = range,
                                LinearCol = emitCol,
                                FlickerPhase = (isWarmFlame || isWarmLampMat || isCandleCage) ? ((i * 0.73f + p * 1.13f) + 0.5f) : 0f,
                                Priority = (isBeachLantern || isChandelier || isCandleCage) ? 1.25f : 1.05f,
                                CanSpawnRealLight = spawnReal,
                                WarmFlame = isWarmFlame || isWarmLampMat
                            });
                            matEmitCount++;
                        }
                    }

                    if (bulbMatToBoost != null) TrackBulbMat(bulbMatToBoost, isWarmLampMat);
                }
            }

            HasSea = foundActiveSea;
            _hasCeiling = foundCeiling;
            FloorY = foundFloor ? detectedFloorY : 0f;
            if (foundActiveSea)
            {
                SeaLevel = foundSeaY;
                _seaCenter = foundSeaCenter;
            }
            else
            {
                SeaLevel = FloorY - 0.10f;
            }

            // Swap the finished scan in.
            _emitters = _emTarget ?? _emitters;
            _switchedOffIds = _swTarget ?? _switchedOffIds;
            _emTarget = null; _swTarget = null;

            VolLightCount = volCount;
            SwitchLampCount = swCount;
            MatEmitCount = matEmitCount;
            FlameLightCount = flameCount;
            LocalLightCount = localLightCount;

            _nextRealLightRank = 0f;

            string logSig = $"Sea={HasSea} (floorY={FloorY:F2}, seaY={SeaLevel:F3}), Emitters={_emitters.Count} (vol={volCount}, sw={swCount}, flm={flameCount}, lgt={localLightCount}, mat={matEmitCount}), ReusedL={_reusedLights.Count}";
            if (logSig != _lastSceneLog)
            {
                _lastSceneLog = logSig;
                MelonLogger.Msg($"[AgyGfx] Scene: {logSig}");
                if (_emitters.Count > 0)
                {
                    int show = Mathf.Min(16, _emitters.Count);
                    string sample = "";
                    for (int k = 0; k < show; k++)
                    {
                        var em = _emitters[k];
                        if (k > 0) sample += ", ";
                        sample += $"{(em.Label ?? "?")}({em.Pos.x:F1},{em.Pos.y:F1},{em.Pos.z:F1})";
                    }
                    MelonLogger.Msg($"[AgyGfx] SampleEmitters: {sample}");
                }
            }
        }

        private static bool _oceanDrawn;
        private static void UpdateOceanObject()
        {
            bool wantOcean = AgyTuning.UseWater && HasSea && _waterMat != null && _oceanMesh != null;

            if (wantOcean)
            {
                if (_oceanGo == null)
                {
                    _oceanGo = new GameObject("AGY_Ocean3D");
                    UnityEngine.Object.DontDestroyOnLoad(_oceanGo);
                    _oceanGo.hideFlags = HideFlags.HideAndDontSave;
                    _oceanGo.layer = 4; // Water layer
                    var mf = _oceanGo.AddComponent(Il2CppType.Of<MeshFilter>()).TryCast<MeshFilter>();
                    mf.sharedMesh = _oceanMesh;
                    _oceanMr = _oceanGo.AddComponent(Il2CppType.Of<MeshRenderer>()).TryCast<MeshRenderer>();
                    _oceanMr.sharedMaterial = _waterMat;
                    _oceanMr.shadowCastingMode = ShadowCastingMode.Off;
                    _oceanMr.receiveShadows = false;
                }
                _oceanGo.transform.position = _seaCenter;
                if (!_oceanGo.activeSelf) _oceanGo.SetActive(true);
                _oceanDrawn = _oceanMr != null && _oceanMr.enabled;

                var urp = AgyEnvController.Urp;
                if (urp != null && !urp.supportsCameraOpaqueTexture)
                {
                    urp.supportsCameraOpaqueTexture = true;
                    _opaqueForced = true;
                }
            }
            else
            {
                _oceanDrawn = false;
                if (_oceanGo != null && _oceanGo.activeSelf) _oceanGo.SetActive(false);
                if (_opaqueForced)
                {
                    _opaqueForced = false;
                    try { var urp = AgyEnvController.Urp; if (urp != null) urp.supportsCameraOpaqueTexture = false; } catch { }
                }
            }
        }

        private static void RestoreWater()
        {
            if (_oceanGo != null && _oceanGo.activeSelf) _oceanGo.SetActive(false);
            foreach (var kv in _hiddenSeas)
            {
                try { if (kv.Value != null) kv.Value.enabled = true; } catch { }
            }
            foreach (var kv in _hiddenWaves)
            {
                try { if (kv.Value != null) kv.Value.enabled = true; } catch { }
            }
            _hiddenSeas.Clear();
            _hiddenWaves.Clear();
            HasSea = false;

            if (_opaqueForced)
            {
                _opaqueForced = false;
                try { var urp = AgyEnvController.Urp; if (urp != null) urp.supportsCameraOpaqueTexture = false; } catch { }
            }
        }

        // ================================================================== Approach A Real Lights + Emissive Bulbs + 48-Light Deferred Select
        private static void RegisterReusedLight(Light l, string label, GameObject watchGo, float priority)
        {
            if (l == null) return;
            int id = l.GetInstanceID();
            if (_reusedLights.ContainsKey(id)) return;
            bool isSpot = l.type == LightType.Spot;
            float origRange = l.range;
            float origInt = l.intensity;
            _reusedLights[id] = new ReusedLightRec
            {
                Id = id,
                Label = label,
                L = l,
                WatchGo = watchGo,
                OrigGoActive = l.gameObject.activeSelf,
                OrigEnabled = l.enabled,
                OrigRange = origRange,
                OrigInt = origInt,
                OrigMask = l.cullingMask,
                OrigShadows = l.shadows,
                OrigShadowStr = l.shadowStrength,
                // Calibrated for Gogh's RealToon URP (untonemapped Bloom thr=0.80): tight pools & subtle intensities prevent blowout!
                TargetRange = isSpot ? Mathf.Clamp(origRange * 0.40f, 2.6f, 3.8f) : Mathf.Clamp(Mathf.Max(origRange * 2.2f, 1.8f), 1.8f, 2.5f),
                BaseTargetInt = isSpot ? Mathf.Clamp(origInt * 0.40f, 0.34f, 0.62f) : Mathf.Clamp(origInt * 1.35f, 0.26f, 0.42f),
                CurInt = 0f,
                WantOn = false,
                WantShadow = false,
                Modified = false,
                Priority = priority
            };
            _managedLightIds.Add(id);
        }

        private static void RestoreSingleReusedLight(ReusedLightRec r)
        {
            if (r == null || r.L == null) return;
            try
            {
                r.L.enabled = r.OrigEnabled;
                r.L.range = r.OrigRange;
                r.L.intensity = r.OrigInt;
                r.L.cullingMask = r.OrigMask;
                r.L.shadows = r.OrigShadows;
                r.L.shadowStrength = r.OrigShadowStr;
                if (r.L.gameObject.activeSelf != r.OrigGoActive)
                    r.L.gameObject.SetActive(r.OrigGoActive);
                r.Modified = false;
            }
            catch { }
        }

        private static void PruneDeadReusedLights()
        {
            if (_reusedLights.Count == 0) return;
            var dead = new List<int>();
            foreach (var kv in _reusedLights)
            {
                if (kv.Value.L == null) dead.Add(kv.Key);
            }
            for (int i = 0; i < dead.Count; i++)
            {
                _reusedLights.Remove(dead[i]);
                _managedLightIds.Remove(dead[i]);
            }
        }

        private static void EnsureLightPool() { EnsureLightPool(_poolLights.Count); }

        private static void EnsureLightPool(int want)
        {
            want = Mathf.Min(want, MaxRealLights);
            while (_poolLights.Count < want)
            {
                int idx = _poolLights.Count;
                var go = new GameObject($"AGY_PooledLight_{idx}");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                var comp = go.AddComponent(Il2CppType.Of<Light>());
                var l = comp != null ? comp.TryCast<Light>() : null;
                if (l == null) break;
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                l.range = 3.2f;
                l.intensity = 0f;
                l.enabled = false;
                l.cullingMask = LampCullingMask;
                int lid = l.GetInstanceID();
                _managedLightIds.Add(lid);
                _poolLights.Add(new PooledLightSlot
                {
                    Go = go,
                    L = l,
                    LightId = lid,
                    FlickerSeed = 11.3f + idx * 7.17f
                });
            }
        }

        private static void ClearSpawnedLights()
        {
            ActiveRealLightCount = 0;
            foreach (var kv in _reusedLights)
            {
                var r = kv.Value;
                if (r.Modified) RestoreSingleReusedLight(r);
                r.CurInt = 0f;
                r.WantOn = false;
                r.WantShadow = false;
            }
            _reusedLights.Clear();
            _managedLightIds.Clear();

            for (int i = 0; i < _poolLights.Count; i++)
            {
                var slot = _poolLights[i];
                try
                {
                    if (slot.L != null)
                    {
                        slot.L.intensity = 0f;
                        slot.L.enabled = false;
                        _managedLightIds.Add(slot.LightId);
                    }
                }
                catch { }
                slot.CurInt = 0f;
                slot.WantOn = false;
                slot.AssignedLabel = null;
            }
        }

        private struct RealLightCandidate
        {
            public bool IsReused;
            public ReusedLightRec Reused;
            public EmitterRec Emitter;
            public Vector3 Pos;
            public float Score;
            public bool WasActive;
        }

        private static void TickRealLights(float now, float dt)
        {
            var md = AgyPresets.Current;
            float moodMul = (AgyTuning.UseRealLights && AgyTuning.UseBulbs) ? md.PointLightMul * AgyTuning.BulbScale : 0f;

            // The game's own lamp Light components are left exactly as the game has them.
            foreach (var kv in _reusedLights)
            {
                var r = kv.Value;
                if (r.L != null && r.Modified) RestoreSingleReusedLight(r);
                r.WantOn = false; r.WantShadow = false; r.CurInt = 0f;
            }

            float fadeStep = Mathf.Max(dt, 0.001f) / 0.35f;
            if (moodMul <= 0.05f)
            {
                int stillFading = 0;
                for (int i = 0; i < _poolLights.Count; i++)
                {
                    var s = _poolLights[i];
                    s.WantOn = false;
                    if (s.L == null) continue;
                    if (s.CurInt > 0.001f || s.L.enabled)
                    {
                        s.CurInt = Mathf.MoveTowards(s.CurInt, 0f, fadeStep * Mathf.Max(s.BaseTargetInt, 0.8f));
                        s.L.intensity = s.CurInt;
                        s.L.enabled = s.CurInt > 0.005f;
                        if (s.L.enabled) stillFading++;
                    }
                }
                ActiveRealLightCount = stillFading;
                return;
            }

            // Every lamp that is switched on gets its own light. No budget, no ranking, no lamps left out.
            if (now >= _nextRealLightRank)
            {
                _nextRealLightRank = now + 0.85f;
                var cam = AgyEnvController.MainCamera;
                Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;

                var live = new List<EmitterRec>(_emitters.Count);
                for (int i = 0; i < _emitters.Count; i++)
                {
                    var e = _emitters[i];
                    bool isVol = e.Label != null && e.Label.StartsWith("V:", StringComparison.Ordinal);
                    if (!e.CanSpawnRealLight && !isVol) continue;   // lamps the game already lights with an active Light of its own
                    if (e.WatchGo != null && !e.WatchGo.activeInHierarchy) continue;
                    if (e.WatchRenderer != null && !isVol && !e.WatchRenderer.enabled) continue;
                    live.Add(e);
                    if (live.Count >= MaxRealLights) break;
                }
                EnsureLightPool(live.Count);

                // Shadows are the one thing that cannot be given to every lamp: the lamps nearest the viewer cast them.
                int maxShadowLights = Mathf.Clamp(AgyTuning.LampShadows, 0, 8);
                var shadowSet = new HashSet<int>();
                if (AgyTuning.UseShadows)
                {
                    var idx = new List<int>(live.Count);
                    for (int i = 0; i < live.Count; i++) idx.Add(i);
                    idx.Sort((a, b) => (live[a].Pos - cp).sqrMagnitude.CompareTo((live[b].Pos - cp).sqrMagnitude));
                    for (int i = 0; i < idx.Count && shadowSet.Count < maxShadowLights; i++) shadowSet.Add(idx[i]);
                }

                // Keep each pooled light on the lamp it already has, so nothing pops when the list is rebuilt.
                var slotUsed = new bool[_poolLights.Count];
                var emAssigned = new bool[live.Count];
                for (int ei = 0; ei < live.Count; ei++)
                {
                    for (int si = 0; si < _poolLights.Count; si++)
                    {
                        if (slotUsed[si] || !_poolLights[si].WantOn) continue;
                        if ((_poolLights[si].SourcePos - live[ei].Pos).sqrMagnitude < 0.05f * 0.05f)
                        {
                            AssignPoolSlot(_poolLights[si], live[ei], shadowSet.Contains(ei));
                            slotUsed[si] = true; emAssigned[ei] = true;
                            break;
                        }
                    }
                }
                int free = 0;
                for (int ei = 0; ei < live.Count; ei++)
                {
                    if (emAssigned[ei]) continue;
                    while (free < _poolLights.Count && slotUsed[free]) free++;
                    if (free >= _poolLights.Count) break;
                    _poolLights[free].CurInt = 0f;
                    AssignPoolSlot(_poolLights[free], live[ei], shadowSet.Contains(ei));
                    slotUsed[free] = true;
                }
                for (int si = 0; si < _poolLights.Count; si++)
                    if (!slotUsed[si]) { _poolLights[si].WantOn = false; _poolLights[si].WantShadow = false; }
            }

            // Lamp brightness is defined by what reaches the screen, so it follows the game's exposure for the hour.
            float expMul = Mathf.Pow(2f, AgyEnvController.GameExposure + AgyTuning.ExposureOffset);
            float expNorm = Mathf.Clamp(1.87f / Mathf.Max(expMul, 0.01f), 0.25f, 2.0f);
            _lastAmbHeadroom = expNorm;

            int activeCount = 0;
            for (int i = 0; i < _poolLights.Count; i++)
            {
                var s = _poolLights[i];
                if (s.L == null) continue;
                float target = s.WantOn ? s.BaseTargetInt * moodMul * expNorm : 0f;
                s.CurInt = Mathf.MoveTowards(s.CurInt, target, fadeStep * Mathf.Max(s.BaseTargetInt, 0.8f));
                if (s.CurInt > 0.005f)
                {
                    float flick = s.FlickerSeed > 0f ? (0.94f + 0.12f * Mathf.PerlinNoise(now * 2.4f, s.FlickerSeed)) : 1.0f;
                    s.Go.transform.position = s.TargetPos;
                    LightType wantType = s.IsSpot ? LightType.Spot : LightType.Point;
                    if (s.L.type != wantType) s.L.type = wantType;
                    if (s.IsSpot)
                    {
                        s.Go.transform.rotation = Quaternion.LookRotation(s.TargetDir.sqrMagnitude > 0.01f ? s.TargetDir : Vector3.down);
                        s.L.spotAngle = s.SpotAngle;
                        s.L.innerSpotAngle = s.SpotAngle * 0.45f;
                    }
                    s.L.color = s.TargetCol;
                    s.L.range = s.TargetRange;
                    s.L.intensity = s.CurInt * flick;
                    if (s.L.cullingMask != LampCullingMask) s.L.cullingMask = LampCullingMask;
                    LightShadows shMode = s.WantShadow ? LightShadows.Soft : LightShadows.None;
                    if (s.L.shadows != shMode)
                    {
                        s.L.shadows = shMode;
                        if (shMode != LightShadows.None)
                        {
                            s.L.shadowStrength = 0.85f;
                            s.L.shadowBias = 0.03f;
                            s.L.shadowNormalBias = 0.25f;
                            s.L.shadowNearPlane = 0.40f;   // the lamp's own shade and cage do not block it
                        }
                    }
                    if (!s.L.enabled) s.L.enabled = true;
                    activeCount++;
                }
                else if (s.L.enabled)
                {
                    s.L.intensity = 0f;
                    s.L.shadows = LightShadows.None;
                    s.L.enabled = false;
                }
            }
            ActiveRealLightCount = activeCount;
        }

        // How each kind of lamp lights: where the light sits, its shape, how far it reaches and how strong it is.
        private static void AssignPoolSlot(PooledLightSlot slot, EmitterRec e, bool castShadow)
        {
            bool isCampfire = e.Label != null && e.Label.StartsWith("F:Fire:", StringComparison.Ordinal);
            bool isCandle = e.Label != null && (e.Label.StartsWith("F:Candle:", StringComparison.Ordinal) || e.Label.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0);
            bool isDownSpot = !isCampfire && !isCandle && e.SpotCos > -0.5f;
            // The light sits just outside the lamp's own shade so the shade does not swallow it.
            Vector3 offset = isCampfire ? new Vector3(0f, 0.26f, 0f)
                           : (isCandle ? new Vector3(0f, 0.14f, 0f)
                           : (isDownSpot ? new Vector3(0f, -0.10f, 0f)
                           : (e.Pos.y > 1.85f ? new Vector3(0f, -0.28f, 0f) : new Vector3(0f, 0.24f, 0f))));
            slot.AssignedLabel = e.Label;
            slot.SourcePos = e.Pos;
            slot.TargetPos = e.Pos + offset;
            slot.IsSpot = isDownSpot;
            slot.TargetDir = e.Dir.sqrMagnitude > 0.01f ? e.Dir.normalized : Vector3.down;
            slot.SpotAngle = 112f;
            float pk = Mathf.Max(e.LinearCol.r, Mathf.Max(e.LinearCol.g, e.LinearCol.b));
            Color norm = pk > 0.01f ? new Color(e.LinearCol.r / pk, e.LinearCol.g / pk, e.LinearCol.b / pk, 1f) : new Color(1f, 0.84f, 0.60f, 1f);
            Color srgb = new Color(Mathf.Pow(norm.r, 0.45f), Mathf.Pow(norm.g, 0.45f), Mathf.Pow(norm.b, 0.45f), 1f);
            slot.TargetCol = isCampfire ? new Color(1.00f, 0.68f, 0.36f, 1f)
                           : (isCandle ? new Color(1.00f, 0.76f, 0.44f, 1f)
                           : Color.Lerp(srgb, new Color(1.00f, 0.90f, 0.74f, 1f), 0.12f));   // the lamp's own colour
            slot.TargetRange = isCampfire ? 6.0f : (isCandle ? 3.0f : (isDownSpot ? 6.5f : 4.5f));
            bool isWall = !isDownSpot && e.Label != null && e.Label.StartsWith("S:", StringComparison.Ordinal);
            bool isCeiling = isDownSpot && e.Label != null && !e.Label.StartsWith("V:", StringComparison.Ordinal);
            slot.BaseTargetInt = (isCampfire ? 1.0f : (isCandle ? 0.34f : (isCeiling ? 3.2f : (isDownSpot ? 1.1f : (isWall ? 0.6f : 0.9f))))) * AgyTuning.LampGain;
            slot.FlickerSeed = e.WarmFlame ? (11.3f + (e.FlickerPhase > 0f ? e.FlickerPhase : 2.1f)) : 0f;
            slot.WantOn = true;
            slot.WantShadow = castShadow;
        }

        private static bool ColNe(Color a, Color b) => a.r != b.r || a.g != b.g || a.b != b.b || a.a != b.a;

        private static void UpdateBulbLights()
        {
            var md = AgyPresets.Current;
            float emitMul = AgyTuning.UseBulbs ? md.BulbEmitMul * AgyTuning.BulbScale : 0f;
            foreach (var kv in _bulbMats)
            {
                var rec = kv.Value;
                if (rec.Mat == null) continue;
                try
                {
                    if (emitMul > 0.14f && rec.HasMain && !rec.HasEmission)
                    {
                        // The game's toon material: a lamp that is on is a material whose main colour is far above 1 (its own lit
                        // lamps are at 3.3 to 4.6). A bulb left at 1 is a white thing that does not glow.
                        Color o = rec.OrigMain;
                        float op = Mathf.Max(Mathf.Max(o.r, Mathf.Max(o.g, o.b)), 1e-3f);
                        float peak = Mathf.Min(1f + 1.8f * emitMul, 4f);
                        if (op < peak)
                        {
                            var hue = Color.Lerp(new Color(o.r / op, o.g / op, o.b / op, 1f), new Color(1f, 0.86f, 0.62f, 1f), 0.35f);
                            var want = new Color(hue.r * peak, hue.g * peak, hue.b * peak, o.a);
                            // (written only when it differs: a material set every frame is re-uploaded every frame)
                            if (ColNe(rec.Mat.GetColor(Sid.PMainColor), want)) rec.Mat.SetColor(Sid.PMainColor, want);
                            rec.Boosted = true;
                        }
                    }
                    else if (emitMul > 0.14f)
                    {
                        if (!rec.Mat.IsKeywordEnabled("_EMISSION")) rec.Mat.EnableKeyword("_EMISSION");
                        float origPeak = Mathf.Max(rec.OrigEmission.r, Mathf.Max(rec.OrigEmission.g, rec.OrigEmission.b));
                        Color targetEmit;
                        if (origPeak > 0.12f)
                            targetEmit = rec.OrigEmission * (1.0f + 0.06f * emitMul);
                        else
                            targetEmit = new Color(1.25f, 0.92f, 0.52f, 1f) * emitMul;

                        if (ColNe(rec.Mat.GetColor(Sid.PEmissionColor), targetEmit)) rec.Mat.SetColor(Sid.PEmissionColor, targetEmit);
                        rec.Boosted = true;
                    }
                    else if (rec.Boosted)
                    {
                        RestoreBulbMat(rec);
                    }
                }
                catch { }
            }
        }

        private static void RestoreBulbMat(BulbMatRec rec)
        {
            if (rec.Mat == null) return;
            try
            {
                if (rec.HasEmission)
                {
                    rec.Mat.SetColor(Sid.PEmissionColor, rec.OrigEmission);
                    if (!rec.OrigKeyword) rec.Mat.DisableKeyword("_EMISSION");
                }
                else if (rec.HasMain) rec.Mat.SetColor(Sid.PMainColor, rec.OrigMain);
                rec.Boosted = false;
            }
            catch { }
        }

        private static void RestoreBulbMats()
        {
            foreach (var kv in _bulbMats) RestoreBulbMat(kv.Value);
            _bulbMats.Clear();
        }

        private static void TickGlowSelect(float now)
        {
            if (now < _nextGlowSelect) return;
            _nextGlowSelect = now + 0.12f;

            var md = AgyPresets.Current;
            float scale = AgyTuning.UseBulbs ? AgyTuning.BulbScale : 0f;
            if (!AgyTuning.UseBulbs || scale <= 0.01f || _emitters.Count == 0 ||
                (md.PointLightMul <= 0.005f && md.AirHaloStr <= 0.005f && md.WaterStreakStr <= 0.005f))
            {
                ActiveShaderLightCount = 0;
                Shader.SetGlobalVector(Sid.PAGY_GlowParams, default(Vector4));
                return;
            }

            var cam = AgyEnvController.MainCamera;
            Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            Vector3 cf = cam != null ? cam.transform.forward : Vector3.forward;

            var order = new List<int>(_emitters.Count);
            for (int i = 0; i < _emitters.Count; i++)
            {
                var e = _emitters[i];
                if (e.WatchGo != null && !e.WatchGo.activeInHierarchy) continue;
                // Only check WatchRenderer.enabled for non-VolumetricLight emitters (VolumetricLight autoToggle may hide distant cones off-angle)
                if (e.WatchRenderer != null && (e.Label == null || !e.Label.StartsWith("V:", StringComparison.Ordinal)) && !e.WatchRenderer.enabled) continue;
                order.Add(i);
            }

            // When total active lamps <= 48, keep EVERY lamp uploaded in a fixed deterministic order (ZERO camera-angle popping!)
            // Only when > 48 do we rank by view-forward relevance + distance.
            if (order.Count > MaxShaderLights)
            {
                order.Sort((a, b) =>
                {
                    var ea = _emitters[a];
                    var eb = _emitters[b];
                    Vector3 da = FM.V3(ea.Pos.x - cp.x, ea.Pos.y - cp.y, ea.Pos.z - cp.z);
                    Vector3 db = FM.V3(eb.Pos.x - cp.x, eb.Pos.y - cp.y, eb.Pos.z - cp.z);
                    float fa = FM.Dot(FM.Normalized(da), cf) > -0.15f ? 0.45f : 1.0f;
                    float fb = FM.Dot(FM.Normalized(db), cf) > -0.15f ? 0.45f : 1.0f;
                    float sa = (FM.Dot(da, da) * fa) / FM.Max(ea.Priority * ea.Priority, 0.25f);
                    float sb = (FM.Dot(db, db) * fb) / FM.Max(eb.Priority * eb.Priority, 0.25f);
                    return sa.CompareTo(sb);
                });
            }

            if (_glowPosArr == null || _glowPosArr.Length != MaxShaderLights)
            {
                _glowPosArr = new Il2CppStructArray<Vector4>(MaxShaderLights);
                _glowColArr = new Il2CppStructArray<Vector4>(MaxShaderLights);
                _glowDirArr = new Il2CppStructArray<Vector4>(MaxShaderLights);
                _glowAuxArr = new Il2CppStructArray<Vector4>(MaxShaderLights);
            }
            if (_glowLitArr == null) _glowLitArr = new Il2CppStructArray<Vector4>(MaxShaderLights);

            int gc = FM.Min(MaxShaderLights, order.Count);
            var mdL = AgyPresets.Current;
            ActiveShaderLightCount = gc;
            for (int i = 0; i < MaxShaderLights; i++)
            {
                if (i < gc)
                {
                    var e = _emitters[order[i]];
                    bool coveredByReal = IsCoveredByActiveRealLight(e.Pos);
                    // a plain downlight lights a pool under itself, not the whole half of the room below it
                    float spotCos = (e.SpotCos > -0.5f && e.SpotCos < 0.5f) ? 0.80f : e.SpotCos;
                    float encodedSpot = coveredByReal ? (spotCos - 2.0f) : spotCos;
                    // Lamps that stand close together each get a smaller pool, so a row of them stays a row of pools.
                    float nn = 99f;
                    for (int j = 0; j < gc; j++)
                    {
                        if (j == i) continue;
                        float dd = FM.Dist2(_emitters[order[j]].Pos, e.Pos);
                        if (dd > 0.09f && dd < nn) nn = dd;
                    }
                    float pool = FM.Clamp(FM.Sqrt(nn) / 1.8f, 0.40f, 1f);
                    LampProfile(e, pool, FM.Sqrt(nn), out float lampI, out float lampSrc, out float lampRange, out float lampWarm, out float lampCone);
                    _glowAuxArr[i] = FM.V4(lampI, lampSrc, lampWarm, lampCone);
                    _glowPosArr[i] = FM.V4(e.Pos.x, e.Pos.y, e.Pos.z, lampRange);
                    { var hv = FM.V4(e.Pos.x, e.Pos.y, e.Pos.z, lampRange); if (!FM.Eq4(_haloPosM[i], hv)) { _haloPosM[i] = hv; _haloVer++; } }
                    {
                        // The colour of the light a lamp gives: white lamps warm, coloured lamps keep their colour as accents.
                        float cr = e.LinearCol.r * scale, cg = e.LinearCol.g * scale, cb = e.LinearCol.b * scale;
                        float cm = FM.Max(FM.Max(cr, FM.Max(cg, cb)), 1e-3f);
                        cr /= cm; cg /= cm; cb /= cm;
                        float sat = 1f - FM.Min(cr, FM.Min(cg, cb));
                        float vivid = FM.SmoothStep(0f, 1f, FM.Clamp01((sat - 0.45f) / 0.35f));
                        float wm = lampWarm * (1f - vivid);
                        // At a clear sunset everything is orange already: lamp light is then a cleaner white, or a room turns
                        // into one orange-brown cast.
                        float duskK = (1f - FM.Clamp01(mdL.IsNight)) * FM.Clamp01((0.30f - mdL.FallbackSunDir.y) / 0.10f) * (1f - FM.Clamp01(mdL.Rain));
                        _glowLitArr[i] = FM.V4(
                            FM.Lerp(FM.Pow(FM.Max(cr, 0f), 0.92f), 1.00f, wm),
                            FM.Lerp(FM.Pow(FM.Max(cg, 0f), 0.92f), FM.Lerp(0.60f, 0.82f, duskK), wm),
                            FM.Lerp(FM.Pow(FM.Max(cb, 0f), 0.92f), FM.Lerp(0.28f, 0.62f, duskK), wm),
                            1f - 0.55f * vivid);
                    }
                    _glowColArr[i] = FM.V4(e.LinearCol.r * scale, e.LinearCol.g * scale, e.LinearCol.b * scale, e.FlickerPhase);
                    _glowDirArr[i] = FM.V4(e.Dir.x, e.Dir.y, e.Dir.z, encodedSpot);
                }
                else
                {
                    _glowPosArr[i] = FM.V4(0, -9999, 0, 1);
                    _glowColArr[i] = default(Vector4);
                    _glowDirArr[i] = FM.V4(0, -1, 0, -1);
                    _glowAuxArr[i] = default(Vector4);
                    _glowLitArr[i] = default(Vector4);
                }
            }

            if (_haloCountM != gc) { _haloCountM = gc; _haloVer++; }
            Shader.SetGlobalVectorArray(Sid.PAGY_GlowPos, _glowPosArr);
            Shader.SetGlobalVectorArray(Sid.PAGY_GlowCol, _glowColArr);
            Shader.SetGlobalVectorArray(Sid.PAGY_GlowDir, _glowDirArr);
            Shader.SetGlobalVectorArray(Sid.PAGY_GlowAux, _glowAuxArr);
            Shader.SetGlobalVectorArray(Sid.PAGY_GlowLit, _glowLitArr);
            try { BuildLampGrid(gc); } catch (Exception ex) { Once("lampgrid", ex); Shader.SetGlobalVector(Sid.PAGY_LampGridP, default(Vector4)); }
            // Lamp brightness is defined by what reaches the screen, so it follows the game's exposure for the hour.
            float expMulL = FM.Pow(2f, AgyEnvController.GameExposure + AgyTuning.ExposureOffset);
            float lampGain = md.PointLightMul * scale * AgyTuning.LampGain * FM.Clamp(1.87f / FM.Max(expMulL, 0.01f), 0.25f, 1.30f);
            // (the lower level for lamps under a roof is for rooms with many lamps, where their light piles up into an even
            //  glare; a place with a handful of lamps keeps each lamp at full strength)
            _manyLampsK = FM.Clamp01((gc - 6f) / 14f);
            Shader.SetGlobalVector(Sid.PAGY_GlowParams, FM.V4(gc, lampGain, md.AirHaloStr * scale, md.WaterStreakStr * scale));
        }

        // A flat grid over the room listing which lamps can reach each cell, so a pixel only looks at the few
        // lamps near it instead of at all of them.
        private const int GridN = 32, ListW = 128;
        private static Texture2D _lampGrid, _lampList;
        private static Il2CppStructArray<Color> _gridPx, _listPx;
        private static int _gridHash;
        private static void BuildLampGrid(int gc)
        {
            if (gc <= 0) { Shader.SetGlobalVector(Sid.PAGY_LampGridP, Vector4.zero); return; }
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            int hash = gc * 7919;
            for (int i = 0; i < gc; i++)
            {
                Vector4 p = _glowPosArr[i];
                minX = FM.Min(minX, p.x - p.w); maxX = FM.Max(maxX, p.x + p.w);
                minZ = FM.Min(minZ, p.z - p.w); maxZ = FM.Max(maxZ, p.z + p.w);
                unchecked { hash = hash * 31 + FM.RoundToInt(p.x * 8f) * 73 + FM.RoundToInt(p.z * 8f) * 131 + FM.RoundToInt(p.y * 8f) * 17 + FM.RoundToInt(p.w * 8f); }
            }
            float cell = FM.Max(FM.Max(maxX - minX, maxZ - minZ) / GridN, 1.0f);
            if (_lampGrid == null)
            {
                _lampGrid = new Texture2D(GridN, GridN, TextureFormat.RGBAFloat, false, true) { name = "AGY_LampGrid", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                _lampList = new Texture2D(ListW, ListW, TextureFormat.RGBAFloat, false, true) { name = "AGY_LampList", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                _gridPx = new Il2CppStructArray<Color>(GridN * GridN);
                _listPx = new Il2CppStructArray<Color>(ListW * ListW);
                _gridHash = 0;
            }
            if (hash != _gridHash)
            {
                _gridHash = hash;
                int cap = ListW * ListW, used = 0;
                for (int gz = 0; gz < GridN; gz++)
                {
                    for (int gx = 0; gx < GridN; gx++)
                    {
                        float x0 = minX + gx * cell, x1 = x0 + cell, z0 = minZ + gz * cell, z1 = z0 + cell;
                        int start = used, n = 0;
                        for (int i = 0; i < gc && used < cap && n < 96; i++)
                        {
                            Vector4 p = _glowPosArr[i];
                            float dx = FM.Max(FM.Max(x0 - p.x, 0f), p.x - x1);
                            float dz = FM.Max(FM.Max(z0 - p.z, 0f), p.z - z1);
                            if (dx * dx + dz * dz > p.w * p.w) continue;
                            _listPx[used++] = FM.Col(i, 0f, 0f, 0f);
                            n++;
                        }
                        _gridPx[gz * GridN + gx] = FM.Col(start, n, 0f, 0f);
                    }
                }
                _lampGrid.SetPixels(_gridPx); _lampGrid.Apply(false, false);
                try { BuildWaterLampGrid(gc); } catch (Exception ex) { Once("wlampgrid", ex); _wGridValid = false; }
                _lampList.SetPixels(_listPx); _lampList.Apply(false, false);
                LampGridEntries = used;
            }
            Shader.SetGlobalTexture(Sid.PAGY_LampGrid, _lampGrid);
            Shader.SetGlobalTexture(Sid.PAGY_LampList, _lampList);
            Shader.SetGlobalVector(Sid.PAGY_LampGridP, FM.V4(minX, minZ, 1f / cell, 1f));
            if (AgyTuning.UseWaterLampGrid && _wGridValid && _wLampGrid != null)
            {
                Shader.SetGlobalTexture(Sid.PAGY_WLampGrid, _wLampGrid);
                Shader.SetGlobalTexture(Sid.PAGY_WLampList, _wLampList);
                Shader.SetGlobalVector(Sid.PAGY_WLampGridP, _wGridP);
            }
            else Shader.SetGlobalVector(Sid.PAGY_WLampGridP, default(Vector4));
        }

        // The grid for the lamps' reflections on the sea (LanternWaterStreaks): a lamp reaches 3.2x its range there.
        // Every lamp whose reach touches a cell is listed for it, in lamp order, with no cap: when the list would not
        // fit, the grid is left off and the sea looks at every lamp as before.
        private const int WListW = 256;
        private static Texture2D _wLampGrid, _wLampList;
        private static Il2CppStructArray<Color> _wGridPx, _wListPx;
        private static bool _wGridValid;
        private static Vector4 _wGridP;
        private static void BuildWaterLampGrid(int gc)
        {
            _wGridValid = false;
            if (gc <= 0) return;
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < gc; i++)
            {
                Vector4 p = _glowPosArr[i];
                float r = p.w * 3.2f;
                minX = FM.Min(minX, p.x - r); maxX = FM.Max(maxX, p.x + r);
                minZ = FM.Min(minZ, p.z - r); maxZ = FM.Max(maxZ, p.z + r);
            }
            float cell = FM.Max(FM.Max(maxX - minX, maxZ - minZ) / GridN, 1.0f);
            if (_wLampGrid == null)
            {
                _wLampGrid = new Texture2D(GridN, GridN, TextureFormat.RGFloat, false, true) { name = "AGY_WLampGrid", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                _wLampList = new Texture2D(WListW, WListW, TextureFormat.RFloat, false, true) { name = "AGY_WLampList", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                _wGridPx = new Il2CppStructArray<Color>(GridN * GridN);
                _wListPx = new Il2CppStructArray<Color>(WListW * WListW);
            }
            int cap = WListW * WListW, used = 0;
            for (int gz = 0; gz < GridN; gz++)
            {
                for (int gx = 0; gx < GridN; gx++)
                {
                    float x0 = minX + gx * cell, x1 = x0 + cell, z0 = minZ + gz * cell, z1 = z0 + cell;
                    int start = used, n = 0;
                    for (int i = 0; i < gc; i++)
                    {
                        Vector4 p = _glowPosArr[i];
                        float r = p.w * 3.2f;
                        float dx = FM.Max(FM.Max(x0 - p.x, 0f), p.x - x1);
                        float dz = FM.Max(FM.Max(z0 - p.z, 0f), p.z - z1);
                        // (a small margin: the shader tests the exact distance)
                        if (dx * dx + dz * dz > r * r * 1.0001f + 1e-4f) continue;
                        if (used >= cap) return;
                        _wListPx[used++] = FM.Col(i, 0f, 0f, 0f);
                        n++;
                    }
                    _wGridPx[gz * GridN + gx] = FM.Col(start, n, 0f, 0f);
                }
            }
            _wLampGrid.SetPixels(_wGridPx); _wLampGrid.Apply(false, false);
            _wLampList.SetPixels(_wListPx); _wLampList.Apply(false, false);
            _wGridP = FM.V4(minX, minZ, 1f / cell, 1f);
            _wGridValid = true;
            WaterGridEntries = used;
        }
        public static int WaterGridEntries;
        public static int LampGridEntries;

        // How each kind of lamp lights. Strength is given as the light arriving at a reference distance;
        // cone is the cosine of the half-angle a downlight / spot throws its pool in (-1 = all round).
        private static void LampProfile(EmitterRec e, float pool, float nnDist, out float inten, out float src, out float range, out float warm, out float cone)
        {
            string l = e.Label ?? "";
            bool fire = l.StartsWith("F:Fire:", StringComparison.Ordinal);
            bool candle = l.StartsWith("F:Candle:", StringComparison.Ordinal) || l.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0;
            bool spot = e.SpotCos > -0.5f;
            bool vol = l.StartsWith("V:", StringComparison.Ordinal);
            bool bulb = l.IndexOf("Chandelier", StringComparison.OrdinalIgnoreCase) >= 0;      // small bulbs on a string
            float at, dist;
            cone = -1f;
            // A lamp gives a pool: brightest beside it, fading out smoothly over a couple of metres. (src is how wide the bright
            // middle is; a small one gave a hot spot and nothing round it.)
            bool beach = l.IndexOf("P_Light", StringComparison.Ordinal) >= 0;
            if (fire) { at = 0.40f; dist = 1.2f; src = 1.10f; range = 5.0f; warm = 0.95f; }
            else if (candle) { at = 0.16f; dist = 0.6f; src = 0.45f; range = 2.0f; warm = 0.95f; }
            else if (spot && !vol) { at = 0.22f; dist = 2.4f; src = 1.00f; range = 4.2f; warm = 0.55f; cone = 0.46f; }     // ceiling downlight, track spot: a pool below it
            else if (spot) { at = 0.24f; dist = 2.0f; src = 0.80f; range = 4.6f; warm = 0.55f; cone = FM.Max(e.SpotCos, 0.45f); }   // aimed spot
            else if (bulb) { at = 0.13f; dist = 0.7f; src = 0.45f; range = 1.8f; warm = 0.85f; }
            else if (vol) { at = 0.30f; dist = 0.8f; src = 1.00f; range = 3.6f; warm = 0.92f; }               // lantern / table lamp
            else if (beach) { at = 0.30f; dist = 1.0f; src = 1.10f; range = 4.2f; warm = 0.90f; }             // lantern on the sand
            else if (l.StartsWith("S:", StringComparison.Ordinal)) { at = 0.22f; dist = 1.0f; src = 0.80f; range = 3.0f; warm = 0.70f; }   // wall lamp
            else { at = 0.20f; dist = 1.0f; src = 0.70f; range = 2.6f; warm = 0.75f; }
            if (spot) at *= FM.Lerp(0.40f, 1f, FM.Clamp01((nnDist - 0.9f) / 2.1f));
            else { src *= pool; dist *= pool; range *= FM.Lerp(0.55f, 1f, pool); at *= FM.Lerp(0.65f, 1f, pool); }
            float win = 1f - (dist * dist) / (range * range);
            inten = at * (dist * dist + src * src) / (src * src) / FM.Max(win * win, 0.05f);
        }

        private static void LampProfile(EmitterRec e, out float inten, out float src, out float range)
        {
            string l = e.Label ?? "";
            bool fire = l.StartsWith("F:Fire:", StringComparison.Ordinal);
            bool candle = l.StartsWith("F:Candle:", StringComparison.Ordinal) || l.IndexOf("Candle", StringComparison.OrdinalIgnoreCase) >= 0;
            bool spot = e.SpotCos > -0.5f;
            bool vol = l.StartsWith("V:", StringComparison.Ordinal);
            bool bulb = l.IndexOf("Chandelier", StringComparison.OrdinalIgnoreCase) >= 0;      // small bulbs on a string
            if (fire) { inten = 1.7f; src = 0.60f; range = 7.0f; }
            else if (candle) { inten = 0.60f; src = 0.30f; range = 3.2f; }
            else if (spot && !vol) { inten = 1.25f; src = 1.00f; range = 7.5f; }             // ceiling downlight
            else if (spot) { inten = 1.3f; src = 0.70f; range = 6.5f; }                      // aimed spot
            else if (bulb) { inten = 0.55f; src = 0.45f; range = 4.0f; }
            else if (vol) { inten = 1.1f; src = 0.50f; range = 5.2f; }                       // lantern / table lamp
            else if (l.StartsWith("S:", StringComparison.Ordinal)) { inten = 0.9f; src = 0.55f; range = 5.0f; }   // wall lamp
            else { inten = 1.0f; src = 0.45f; range = 4.8f; }
        }

        private static bool IsCoveredByActiveRealLight(Vector3 pos)
        {
            if (!AgyTuning.UseRealLights) return false;
            const float d2Max = 1.10f * 1.10f;
            foreach (var kv in _reusedLights)
            {
                var r = kv.Value;
                if (r.L == null || !r.L.enabled || r.CurInt <= 0.02f) continue;
                if ((r.L.transform.position - pos).sqrMagnitude < d2Max) return true;
            }
            for (int i = 0; i < _poolLights.Count; i++)
            {
                var s = _poolLights[i];
                if (s.L == null || !s.L.enabled || s.CurInt <= 0.02f) continue;
                if ((s.TargetPos - pos).sqrMagnitude < d2Max) return true;
            }
            return false;
        }

        // ================================================================== URP Atmosphere FullScreenPass
        private static void HookCameraCallback()
        {
            if (_cameraHookOk) return;
            try
            {
                _beginCamDel = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Camera>>(
                    new Action<ScriptableRenderContext, Camera>(OnBeginCameraRendering));
                RenderPipelineManager.add_beginCameraRendering(_beginCamDel);
                _cameraHookOk = true;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[AgyGfx] Camera hook failed: {ex.Message}");
            }
        }

        // The game's outline pass cannot run on the mod's own depth-only cameras (avatar mask, cover map): it found no colour
        // target there and threw an error into the log on every frame they rendered. It is switched off just for those cameras.
        private static ScriptableRendererFeature _gameOutlineFeature;
        private static bool _gameOutlineOffByUs;
        private static readonly List<ScriptableRendererFeature> _roomOnlyFeatures = new List<ScriptableRendererFeature>();
        private static readonly List<ScriptableRendererFeature> _otherOutlineOff = new List<ScriptableRendererFeature>();
        private static void GateGameOutline(Camera cam)
        {
            try
            {
                if (_gameOutlineFeature == null) return;
                bool own = cam != null && (cam.name ?? "").StartsWith("AGY_", StringComparison.Ordinal);
                if (own)
                {
                    if (!_gameOutlineOffByUs && _gameOutlineFeature.isActive) { _gameOutlineFeature.SetActive(false); _gameOutlineOffByUs = true; }
                    // The mask camera draws only the character layers into a depth target: the room features (volumetric
                    // lights, room-item outlines, transparent stencils) find nothing of theirs there, so they are switched off
                    // while it renders instead of being set up for nothing.
                    if ((cam.name ?? "") == "AGY_AvatarCam")
                        for (int i = 0; i < _roomOnlyFeatures.Count; i++) { var f = _roomOnlyFeatures[i]; if (f != null && f.isActive) { f.SetActive(false); _otherOutlineOff.Add(f); } }
                }
                else
                {
                    if (_gameOutlineOffByUs) { _gameOutlineFeature.SetActive(true); _gameOutlineOffByUs = false; }
                    if (_otherOutlineOff.Count > 0) { for (int i = 0; i < _otherOutlineOff.Count; i++) { try { _otherOutlineOff[i].SetActive(true); } catch { } } _otherOutlineOff.Clear(); }
                }
            }
            catch (Exception ex) { Once("gateOutline", ex); }
        }

        private static void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            AgyAuto.ApplyCam(cam);
            AgyAvatarMask.OnBeginCamera(cam);
            GateGameOutline(cam);
            try
            {
                if (_feature == null) return;
                bool isMain = cam != null && AgyEnvController.MainCameraId != 0 && cam.GetInstanceID() == AgyEnvController.MainCameraId;
                bool want = _atmoWanted && isMain;
                if (isMain) AgyAvatarMask.RenderCmd(ctx, cam);
                if (want != _featureActive)
                {
                    _feature.SetActive(want);
                    _featureActive = want;
                    if (want && !_atmoActiveLogged)
                    {
                        _atmoActiveLogged = true;
                        MelonLogger.Msg($"[AgyGfx] Atmosphere pass ACTIVE on '{cam.name}' (id={cam.GetInstanceID()}).");
                    }
                }
                if (want) { AtmoFramesActive++; BuildHaloTiles(cam); }
            }
            catch { }
        }

        // Which lamps' air glow can show in each part of the screen, so a pixel only looks at those few.
        private const int HaloTX = 16, HaloTY = 9;
        private static readonly Vector4[] _haloPosM = new Vector4[MaxShaderLights];
        private static int _haloCountM;
        private static int _haloVer, _haloBuiltVer = -1, _haloBuiltN = -1;
        private static bool _haloValid;
        private static Vector3 _haloCp, _haloFw, _haloUp;
        private static float _haloTanH, _haloTanW;
        private static readonly int[] _haloCnt = new int[HaloTX * HaloTY];
        private static readonly byte[] _haloList = new byte[HaloTX * HaloTY * MaxShaderLights];
        private static Il2CppStructArray<Vector4> _haloTileArr, _haloIdxArr;
        private static void HaloSpan(float c, float z, float rad, float tanHalf, int T, out int a, out int b)
        {
            float dist = FM.Sqrt(c * c + z * z);
            float th = FM.Atan2(c, z), al = FM.Asin(FM.Min(rad / FM.Max(dist, 1e-4f), 0.999f));
            float lo = th - al, hi = th + al;
            float tlo = lo <= -1.55f ? -1e6f : FM.Tan(lo), thi = hi >= 1.55f ? 1e6f : FM.Tan(hi);
            float u0 = (tlo / tanHalf * 0.5f + 0.5f) * T, u1 = (thi / tanHalf * 0.5f + 0.5f) * T;
            if (u1 < 0f || u0 >= T) { a = 1; b = 0; return; }
            a = FM.Max(0, FM.FloorToInt(u0 - 0.03f)); b = FM.Min(T - 1, FM.FloorToInt(u1 + 0.03f));
        }
        private static void BuildHaloTiles(Camera cam)
        {
            try
            {
                int n = FM.Min(_haloCountM, MaxShaderLights);
                float tanH = FM.Tan(cam.fieldOfView * 0.5f * FM.Deg2Rad);
                float tanW = tanH * cam.aspect;
                if (n <= 0 || n > 250 || tanH < 1e-4f || cam.orthographic) { Shader.SetGlobalVector(Sid.PAGY_HaloFwd, Vector4.zero); return; }
                var tr = cam.transform; Vector3 cp = tr.position, Rt = tr.right, Up = tr.up, Fw = tr.forward;
                // Same camera pose and same lamps as last frame: the tiles uploaded then are still exact.
                if (_haloValid && _haloVer == _haloBuiltVer && n == _haloBuiltN && FM.Eq3(cp, _haloCp) && FM.Eq3(Fw, _haloFw) && FM.Eq3(Up, _haloUp) && tanH == _haloTanH && tanW == _haloTanW) return;
                _haloValid = false;
                Array.Clear(_haloCnt, 0, _haloCnt.Length);
                for (int i = 0; i < n; i++)
                {
                    Vector4 lp = _haloPosM[i];
                    float rad = lp.w * 0.2346f + 0.03f;
                    var d = FM.V3(lp.x - cp.x, lp.y - cp.y, lp.z - cp.z);
                    float z = FM.Dot(d, Fw), x = FM.Dot(d, Rt), y = FM.Dot(d, Up);
                    if (z < -rad) continue;
                    int x0 = 0, x1 = HaloTX - 1, y0 = 0, y1 = HaloTY - 1;
                    if (z > rad * 1.05f + 0.05f)
                    {
                        HaloSpan(x, z, rad, tanW, HaloTX, out x0, out x1);
                        HaloSpan(y, z, rad, tanH, HaloTY, out y0, out y1);
                        if (x0 > x1 || y0 > y1) continue;
                    }
                    for (int ty = y0; ty <= y1; ty++)
                        for (int tx = x0; tx <= x1; tx++)
                        {
                            int t = ty * HaloTX + tx;
                            _haloList[t * MaxShaderLights + _haloCnt[t]++] = (byte)i;
                        }
                }
                if (_haloTileArr == null) { _haloTileArr = new Il2CppStructArray<Vector4>(HaloTX * HaloTY); _haloIdxArr = new Il2CppStructArray<Vector4>(1023); }
                int total = 0;
                for (int t = 0; t < _haloCnt.Length; t++) total += _haloCnt[t];
                if (total > 1023 * 4) { Shader.SetGlobalVector(Sid.PAGY_HaloFwd, Vector4.zero); return; }
                int k = 0; Vector4 cur = Vector4.zero;
                for (int t = 0; t < _haloCnt.Length; t++)
                {
                    int c = _haloCnt[t];
                    _haloTileArr[t] = FM.V4(k, c, 0, 0);
                    for (int q = 0; q < c; q++)
                    {
                        FM.Set(ref cur, k & 3, _haloList[t * MaxShaderLights + q]);
                        if ((k & 3) == 3) _haloIdxArr[k >> 2] = cur;
                        k++;
                    }
                }
                if ((k & 3) != 0) _haloIdxArr[k >> 2] = cur;
                Shader.SetGlobalVectorArray(Sid.PAGY_HaloTile, _haloTileArr);
                Shader.SetGlobalVectorArray(Sid.PAGY_HaloIdx, _haloIdxArr);
                Shader.SetGlobalVector(Sid.PAGY_HaloRight, FM.V4(Rt.x, Rt.y, Rt.z, 1f / tanW));
                Shader.SetGlobalVector(Sid.PAGY_HaloUp, FM.V4(Up.x, Up.y, Up.z, 1f / tanH));
                Shader.SetGlobalVector(Sid.PAGY_HaloFwd, FM.V4(Fw.x, Fw.y, Fw.z, 1f));
                HaloTileAvg = total / (float)_haloCnt.Length;
                _haloValid = true; _haloBuiltVer = _haloVer; _haloBuiltN = n; _haloCp = cp; _haloFw = Fw; _haloUp = Up; _haloTanH = tanH; _haloTanW = tanW;
            }
            catch (Exception ex) { Once("halotiles", ex); try { Shader.SetGlobalVector(Sid.PAGY_HaloFwd, Vector4.zero); } catch { } }
        }
        public static float HaloTileAvg;

        private static string MatInfo(Material m)
        {
            if (m == null) return "null";
            string tex = "";
            try { if (m.HasProperty("_Tex")) { var t = m.GetTexture("_Tex"); tex = t != null ? (" _Tex='" + t.name + "' dim=" + t.dimension + " mips=" + t.mipmapCount + " " + t.width) : " _Tex=null"; } } catch { }
            string extra = "";
            try { if (m.HasProperty("_Tint")) extra += " tint=" + m.GetColor("_Tint"); if (m.HasProperty("_Exposure")) extra += " exp=" + m.GetFloat("_Exposure").ToString("F2"); if (m.HasProperty("_Rotation")) extra += " rot=" + m.GetFloat("_Rotation").ToString("F0"); } catch { }
            return "'" + m.name + "' shader='" + (m.shader != null ? m.shader.name : "?") + "'" + tex + extra;
        }

        public static void AppendRenderDiagnostics(System.Text.StringBuilder sb)
        {
            try
            {
                var view = AgyEnvController.View;
                var mesh = view != null ? view._skyBoxMesh : null;
                sb.AppendLine("SkyMesh: " + (mesh != null ? ("en=" + mesh.enabled + " act=" + mesh.gameObject.activeInHierarchy + " mat=" + MatInfo(mesh.sharedMaterial) + " scale=" + mesh.transform.lossyScale) : "null"));
                sb.AppendLine("Skybox : " + MatInfo(RenderSettings.skybox));
                var setting = view != null ? view._currentRoomLightSetting : null;
                sb.AppendLine("Setting: sky=" + MatInfo(setting != null ? setting.SkyboxMaterial : null) + " amb=" + (setting != null ? setting.AmbientLightColor.ToString() : "-") + " rainPrefab=" + (setting != null && setting.RainPrefab != null ? setting.RainPrefab.name : "null") + " lightPrefab=" + (setting != null && setting.LightPrefab != null ? setting.LightPrefab.name : "null"));
                sb.AppendLine("SkySwap: mesh=" + _skyMeshSwapped + " skybox=" + _skyboxSwapped + " cubeValid=" + _skyCubeValid + " cubeTint=" + _skyCubeTint + " fog=" + RenderSettings.fog + " fogCol=" + RenderSettings.fogColor + " fogMode=" + RenderSettings.fogMode + " fogDen=" + RenderSettings.fogDensity.ToString("F4") + " fogS/E=" + RenderSettings.fogStartDistance.ToString("F0") + "/" + RenderSettings.fogEndDistance.ToString("F0"));
                var cam = AgyEnvController.MainCamera;
                if (cam != null) sb.AppendLine("Cam: clear=" + cam.clearFlags + " bg=" + cam.backgroundColor + " far=" + cam.farClipPlane.ToString("F0") + " hdr=" + cam.allowHDR + " msaa=" + cam.allowMSAA);
            }
            catch (Exception ex) { sb.AppendLine("sky diag error: " + ex.Message); }

            sb.AppendLine($"Bundle: {BundleState} | HasSea={HasSea} Outdoor={Outdoor} FloorY={FloorY:F2} SeaLevel={SeaLevel:F3}");
            sb.AppendLine($"Atmo: wanted={_atmoWanted} featureActive={_featureActive} framesRendered={AtmoFramesActive} copyDepth={(_copyDepthRenderer != null ? _copyDepthRenderer.m_CopyDepthMode.ToString() : "n/a")}");
            sb.AppendLine(AgyCover.Describe());
            sb.AppendLine(AgyAvatarMask.Describe());
            sb.AppendLine($"SceneTweaks: promotedMaterials={PromotedCount} rainDomes={DomeCount}");
            sb.AppendLine($"LampGrid: entries={LampGridEntries} lamps={ActiveShaderLightCount}");
            sb.AppendLine($"Counts: Deferred={ActiveShaderLightCount}/{_emitters.Count} (V:{VolLightCount} S:{SwitchLampCount} F:{FlameLightCount} L:{LocalLightCount} M:{MatEmitCount}) | RealLights={ActiveRealLightCount}/{MaxRealLights} (reusedPool={_reusedLights.Count}, ambHeadroom={_lastAmbHeadroom:F2})");
            sb.AppendLine($"Toggles: Sky={AgyTuning.UseSky} Water={AgyTuning.UseWater} Atmo={AgyTuning.UseAtmo} AO={AgyTuning.UseAo} Lights={AgyTuning.UseLights} RealL={AgyTuning.UseRealLights} Bulbs={AgyTuning.UseBulbs} Post={AgyTuning.UsePost} 4KShd={AgyTuning.UseShadows}");
            sb.AppendLine("--- Active Real Reused Lights ---");
            foreach (var kv in _reusedLights)
            {
                var r = kv.Value;
                if (r.L == null) continue;
                sb.AppendLine($"  Reused '{r.Label}': type={r.L.type} origAct={r.OrigGoActive} want={r.WantOn} en={r.L.enabled} curInt={r.CurInt:F2} rng={r.L.range:F1} shd={r.L.shadows} mask=0x{r.L.cullingMask:X} pos={r.L.transform.position:F2}");
            }
            sb.AppendLine("--- Pooled Real PointLights ---");
            for (int i = 0; i < _poolLights.Count; i++)
            {
                var s = _poolLights[i];
                if (s.L == null || (!s.WantOn && !s.L.enabled)) continue;
                sb.AppendLine($"  Pool[{i}] '{s.AssignedLabel}': want={s.WantOn} en={s.L.enabled} curInt={s.CurInt:F2} rng={s.TargetRange:F1} shd={s.L.shadows} mask=0x{s.L.cullingMask:X} pos={s.TargetPos:F2}");
            }
            sb.AppendLine($"--- Deferred Emitters ({_emitters.Count}) ---");
            for (int i = 0; i < _emitters.Count; i++)
            {
                var e = _emitters[i];
                sb.AppendLine($"  [{i:D2}] {(e.Label ?? "?")} pos={e.Pos:F2} rng={e.Range:F1} col=({e.LinearCol.r:F2},{e.LinearCol.g:F2},{e.LinearCol.b:F2}) spot={e.SpotCos:F2} realOk={e.CanSpawnRealLight}");
            }
        }

        private static bool ContainsFeature(Il2CppSystem.Collections.Generic.List<ScriptableRendererFeature> list, int id)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var f = list[i];
                if (f != null && f.GetInstanceID() == id) return true;
            }
            return false;
        }

        private static void EnsureCopyDepthAfterOpaques(ScriptableRendererData data, ScriptableRenderer live)
        {
            try
            {
                var uLive = live != null ? live.TryCast<UniversalRenderer>() : null;
                var uData = data != null ? data.TryCast<UniversalRendererData>() : null;
                if (uLive == null) return;

                if (!_copyDepthForced)
                {
                    _gCopyDepthMode = uLive.m_CopyDepthMode;
                    _copyDepthRenderer = uLive;
                    _copyDepthData = uData;
                    _copyDepthForced = true;
                }
                if (uLive.m_CopyDepthMode != CopyDepthMode.AfterOpaques)
                {
                    uLive.m_CopyDepthMode = CopyDepthMode.AfterOpaques;
                    if (uData != null) uData.copyDepthMode = CopyDepthMode.AfterOpaques;
                    MelonLogger.Msg("[AgyGfx] CopyDepthMode -> AfterOpaques (full opaque depth enabled for Atmosphere & Water).");
                }
            }
            catch (Exception ex) { Once("copydepth", ex); }
        }

        private static void RestoreCopyDepth()
        {
            if (!_copyDepthForced) return;
            _copyDepthForced = false;
            try
            {
                if (_copyDepthRenderer != null) _copyDepthRenderer.m_CopyDepthMode = _gCopyDepthMode;
                if (_copyDepthData != null) _copyDepthData.copyDepthMode = _gCopyDepthMode;
            }
            catch { }
            _copyDepthRenderer = null;
            _copyDepthData = null;
        }

        private static void TickFeature(float now)
        {
            if (_atmoMat == null || !_cameraHookOk || !AgyTuning.UseAtmo) return;
            if (now < _nextFeatureCheck) return;
            _nextFeatureCheck = now + 2f;

            var urp = AgyEnvController.Urp;
            if (urp == null) return;
            var list = urp.m_RendererDataList;
            if (list == null || list.Length == 0) return;
            int idx = urp.m_DefaultRendererIndex;
            if (idx < 0 || idx >= list.Length) idx = 0;
            var data = list[idx];
            if (data == null) return;

            var renderers = urp.m_Renderers;
            var live = renderers != null && idx < renderers.Length ? renderers[idx] : null;
            if (live == null) return;
            var liveFeatures = live.m_RendererFeatures;
            if (liveFeatures == null) return;

            // Force CopyDepthMode.AfterOpaques so URP copies the FULL opaque hardware depth buffer (including all 1,600+ RealToon meshes!)
            // into _CameraDepthTexture BEFORE both Atmosphere and Transparent Water!
            EnsureCopyDepthAfterOpaques(data, live);
            if (_gameOutlineFeature == null)
            {
                try
                {
                    for (int fi = 0; fi < liveFeatures.Count; fi++)
                    {
                        var gf = liveFeatures[fi];
                        if (gf == null) continue;
                        string tn = gf.GetIl2CppType().Name ?? "";
                        if (tn.IndexOf("SubmeshHideOutlineStencil", StringComparison.Ordinal) >= 0) { _gameOutlineFeature = gf; break; }
                    }
                    _roomOnlyFeatures.Clear();
                    for (int fi = 0; fi < liveFeatures.Count; fi++)
                    {
                        var gf = liveFeatures[fi];
                        if (gf == null) continue;
                        string fn = gf.name ?? "";
                        string tn2 = gf.GetIl2CppType().Name ?? "";
                        // features whose layers are room layers only, or that only add light in the air
                        if (tn2.IndexOf("VolumetricLights", StringComparison.Ordinal) >= 0 || fn == "RoomItemOutline" || fn == "TransparentObjectStencil" || fn == "RenderObjects")
                            _roomOnlyFeatures.Add(gf);
                    }
                }
                catch (Exception ex) { Once("findOutline", ex); }
            }

            if (_feature == null)
            {
                var so = ScriptableObject.CreateInstance(Il2CppType.Of<FullScreenPassRendererFeature>());
                _feature = so != null ? so.TryCast<FullScreenPassRendererFeature>() : null;
                if (_feature == null) { _atmoMat = null; return; }
                _feature.name = "AgyShaders_Atmosphere";
                _feature.hideFlags = HideFlags.HideAndDontSave;
                _feature.passMaterial = _atmoMat;
                _feature.passIndex = 0;
                _feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
                // Request ONLY Depth (NOT Normal!) so URP uses real CopyDepthPass instead of DepthNormalsPrepass (which skips all RealToon meshes!)
                _feature.requirements = ScriptableRenderPassInput.Depth;
                _feature.fetchColorBuffer = true;
                _feature.bindDepthStencilAttachment = false;
                _feature.SetActive(false);
                _featureActive = false;
            }

            if (_feature.m_FullScreenPass == null) _feature.Create();
            if (_feature.m_FullScreenPass == null) { _atmoMat = null; return; }

            int fid = _feature.GetInstanceID();
            if (!ContainsFeature(liveFeatures, fid))
            {
                liveFeatures.Add(_feature);
                MelonLogger.Msg($"[AgyGfx] Atmosphere pass installed on renderer {idx} ({data.name}).");
            }
            var dataFeatures = data.rendererFeatures;
            if (dataFeatures != null && !ContainsFeature(dataFeatures, fid)) dataFeatures.Add(_feature);
        }

        public static void RestoreAll()
        {
            _atmoWanted = false;
            _nextFeatureCheck = 0f;
            try { if (_feature != null && _featureActive) { _feature.SetActive(false); _featureActive = false; } } catch { }
            try { if (_gameOutlineFeature != null && _gameOutlineOffByUs) { _gameOutlineFeature.SetActive(true); _gameOutlineOffByUs = false; } } catch { }
            RestoreCopyDepth();
            RestoreSky();
            RestoreWater();
            RestorePromoted();
            RestoreDomes();
            ClearSpawnedLights();
            RestoreBulbMats();
            try { Shader.SetGlobalVector(Sid.PAGY_GlowParams, Vector4.zero); } catch { }
        }
    }
}

