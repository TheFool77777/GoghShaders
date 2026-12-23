using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppProject.HomeScene.RoomScene;
using Il2CppProject.HomeScene.RoomScene.RoomEnvironmentObject;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GoghShaders.Core
{
    internal static class AgyEnvController
    {
        public static bool Active { get; private set; }
        public static int TimeOfDay { get; private set; }
        public static bool Raining { get; private set; }
        public static Light Sun { get; private set; }
        public static bool SunCastsShadows { get; private set; }
        public static Camera MainCamera { get; private set; }
        public static int MainCameraId { get; private set; }
        public static RoomEnvironmentObjectView View => _view;
        public static UniversalRenderPipelineAsset Urp => _urp;
        public static Vector3 ActiveCelestialDir { get; private set; } = new Vector3(-0.76f, 0.42f, -0.49f).normalized;
        /// <summary>Room furniture + floor light cullingMask dynamically read from Room_Light & Point Light_Floor (excludes avatar layers 10/14/18).</summary>
        public static int RoomLightMask { get; private set; } = 0x20801;
        public static string LastGradeSummary { get; private set; } = "none";

        private static RoomEnvironmentObjectView _view;
        private static float _nextViewSearch, _nextTableSearch, _nextCamSearch, _nextLightScan, _nextSlowTick;
        private static IntPtr _settingPtr;
        private static bool _stateKnown;
        private static int _lastOverride = -2;
        private static bool _force;

        private static readonly List<RoomLightSettingsScriptableObject> _lightTables = new List<RoomLightSettingsScriptableObject>();
        private static readonly HashSet<string> _loggedOnce = new HashSet<string>();

        private sealed class LightRec
        {
            public Light L;
            public float FirstSeen;
            public bool Written;
            public bool Directional;
            public Color GColor, WColor;
            public float GInt, WInt;
            public float GShadow, WShadow;
            public Quaternion GRot, WRot;
            public bool RotWritten;
            public bool RoomOff;      // its parent is RoomLightOFF (read at each 2 s scan: a string from the engine per light per frame otherwise)
        }

        private static readonly Dictionary<int, LightRec> _lights = new Dictionary<int, LightRec>();
        private static readonly List<int> _dead = new List<int>();
        private static readonly Dictionary<string, (Color col, float inten)> _roomOffRefs = new Dictionary<string, (Color, float)>(StringComparer.OrdinalIgnoreCase);
        private static int _sunId;
        private static bool _hasRoomOffRefs;

        // Ambient restore state
        private static bool _ambWritten;
        private static AmbientMode _gAmbMode, _wAmbMode;
        private static Color _gAmbSky, _gAmbEq, _gAmbGnd, _wAmbSky, _wAmbEq, _wAmbGnd;
        private static float _gAmbInt, _wAmbInt;

        // URP shadow restore state
        private static UniversalRenderPipelineAsset _urp;
        private static bool _shWritten;
        private static float _gShadowDist, _wShadowDist;
        private static int _gShadowRes, _wShadowRes;
        private static int _gSoft, _wSoft;

        // URP Post Volume
        private static GameObject _volGo;
        private static Volume _vol;
        private static VolumeProfile _profile;
        private static Tonemapping _tm;
        private static Bloom _bloom;
        private static ColorAdjustments _ca;
        private static ShadowsMidtonesHighlights _smh;
        private static Vignette _vig;
        private static bool _postBroken;
        private static UniversalAdditionalCameraData _camData;
        private static bool _postForced;
        private static IntPtr _gProfilePtr;
        private static Bloom _gBloom;
        private static ColorAdjustments _gCa;
        private static Vignette _gVig;

        /// <summary>The game's bloom for the current hour (everything above BloomThr glows).</summary>
        public static float BloomThr { get; private set; } = 0.8f;
        public static float BloomInt { get; private set; } = 1.5f;
        /// <summary>The game's post exposure (EV) for the current hour; the screen shows scene colour x 2^EV.</summary>
        public static float GameExposure { get; private set; } = 1f;

        private const float NightAmbTarget = 0.32f;
        /// <summary>Night fill factor for flat-bright rooms (1 = room left exactly as the game lit it).</summary>
        public static float NightFill { get; private set; } = 1f;

        private static bool Approx(float a, float b) => Mathf.Abs(a - b) <= 0.001f * Mathf.Max(1f, Mathf.Abs(a));
        private static bool Approx(Color a, Color b) => Approx(a.r, b.r) && Approx(a.g, b.g) && Approx(a.b, b.b);
        private static bool Approx(Quaternion a, Quaternion b) => Mathf.Abs(Quaternion.Dot(a, b)) > 0.9999f;
        private static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        private static Color RainGrey(Color c, float k)
        {
            float l = Luma(c) * 0.92f;
            var g = new Color(l * 0.95f, l * 0.99f, l * 1.07f, c.a);
            return Color.Lerp(c, g, 0.72f * k);
        }

        /// <summary>
        /// Interpolates two Unity lights WITHOUT ever normalizing Light.color up toward 1.0
        /// (RealToon uses Light.color channels directly for toon shading bands, so pushing color to (0.65,0.96,1.0) blows out grass to neon cyan!).
        /// </summary>
        private static void LerpLightSafe(Color cA, float iA, Color cB, float iB, float colorT, float energyT, float scale, out Color outCol, out float outInt)
        {
            outCol = Color.Lerp(cA, cB, Mathf.Clamp01(colorT));
            float lA = Mathf.Max(Luma(cA), 0.05f) * iA;
            float lB = Mathf.Max(Luma(cB), 0.05f) * iB;
            float targetLum = Mathf.Lerp(lA, lB, Mathf.Clamp01(energyT)) * scale;
            float curColLum = Mathf.Max(Luma(outCol), 0.05f);
            outInt = Mathf.Max(targetLum / curColLum, 0f);
        }

        /// <summary>Tint toward <paramref name="tint"/> while scaling overall luminance cleanly by <paramref name="lumScale"/>.</summary>
        private static Color RetintKeepLuma(Color game, Color tint, float amount, float lumScale = 1f)
        {
            float gl = Mathf.Max(Luma(game), 0.04f);
            float tl = Mathf.Max(Luma(tint), 0.01f);
            float k = (gl * lumScale) / tl;
            var scaledGame = new Color(
                Mathf.Clamp(game.r * lumScale, 0f, 2f),
                Mathf.Clamp(game.g * lumScale, 0f, 2f),
                Mathf.Clamp(game.b * lumScale, 0f, 2f),
                game.a);
            var target = new Color(
                Mathf.Clamp(tint.r * k, 0f, 2f),
                Mathf.Clamp(tint.g * k, 0f, 2f),
                Mathf.Clamp(tint.b * k, 0f, 2f),
                game.a);
            return Color.Lerp(scaledGame, target, Mathf.Clamp01(amount));
        }

        private static void Once(string key, Exception ex)
        {
            if (_loggedOnce.Add(key))
                MelonLogger.Warning($"[AgyEnv] {key}: {ex.GetType().Name}: {ex.Message}");
        }

        public static void RequestRefresh() => _force = true;

        public static void OnSceneLoaded()
        {
            _nextViewSearch = 0f;
            _nextLightScan = 0f;
            _nextCamSearch = 0f;
            _force = true;
        }

        public static void Update(float now, float dt, bool modOn)
        {
            try { EnsureView(now); } catch (Exception ex) { Once("view", ex); }

            bool want = modOn && _view != null;
            if (want != Active)
            {
                Active = want;
                _force = true;
                if (!want) RestoreAll();
            }

            if (!Active)
            {
                if (_vol != null && _vol.enabled) _vol.enabled = false;
                return;
            }

            bool moving = AgyPresets.Tick(dt);
            UpdateCamera(now);

            bool forced = _force;
            bool slow = forced || moving || now >= _nextSlowTick;
            if (slow)
            {
                _nextSlowTick = now + 0.1f;
                _force = false;
                try { DetectState(now); } catch (Exception ex) { Once("state", ex); }
            }

            try { TickLights(now, forced); } catch (Exception ex) { Once("lights", ex); }
            try { TickAmbient(); } catch (Exception ex) { Once("ambient", ex); }

            if (slow)
            {
                try { TickShadows(); } catch (Exception ex) { Once("shadows", ex); }
                try { TickPost(); } catch (Exception ex) { Once("post", ex); _postBroken = true; }
            }
        }

        private static void EnsureView(float now)
        {
            if (_view != null) return;
            if (now < _nextViewSearch) return;
            _nextViewSearch = now + 1f;
            var found = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<RoomEnvironmentObjectView>(), FindObjectsSortMode.None);
            if (found != null && found.Length > 0)
            {
                _view = found[0].TryCast<RoomEnvironmentObjectView>();
                if (_view != null)
                {
                    _settingPtr = IntPtr.Zero;
                    _stateKnown = false;
                    _force = true;
                    MelonLogger.Msg("[AgyEnv] RoomEnvironmentObjectView attached.");
                }
            }
        }

        private static void DetectState(float now)
        {
            if (_view == null) return;

            var setting = _view._currentRoomLightSetting;
            bool rain = _view._rainFlag;
            IntPtr ptr = setting != null ? setting.Pointer : IntPtr.Zero;

            int tod = TimeOfDay;
            if (AgyTuning.ProfileOverride >= 0)
            {
                tod = AgyTuning.ProfileOverride % 3;
                rain = AgyTuning.ProfileOverride >= 3;
            }
            else if (ptr != _settingPtr || !_stateKnown || _lastOverride >= 0)
            {
                if (setting != null) tod = ResolveTime(setting, now, tod);
            }

            _lastOverride = AgyTuning.ProfileOverride;
            _settingPtr = ptr;
            if (tod == TimeOfDay && rain == Raining && _stateKnown) return;

            bool first = !_stateKnown;
            TimeOfDay = tod;
            Raining = rain;
            _stateKnown = true;

            int profile = Mathf.Clamp(tod + (rain ? 3 : 0), 0, AgyPresets.All.Length - 1);
            AgyPresets.SetTarget(profile, first);
            _force = true;
            _nextLightScan = 0f;
            AgyRenderManager.OnStateChanged();
            MelonLogger.Msg($"[AgyEnv] Mood -> {AgyPresets.Labels[profile]}");
        }

        private static void FindLightTables()
        {
            _lightTables.Clear();
            try
            {
                var all = Resources.FindObjectsOfTypeAll(Il2CppType.Of<RoomLightSettingsScriptableObject>());
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        var t = all[i] != null ? all[i].TryCast<RoomLightSettingsScriptableObject>() : null;
                        if (t != null) _lightTables.Add(t);
                    }
                }
            }
            catch (Exception ex) { Once("tables", ex); }
        }

        private static int ResolveTime(RoomLightSetting setting, float now, int fallback)
        {
            int t0 = MatchTable(setting);
            if (t0 < 0 && now >= _nextTableSearch)
            {
                _nextTableSearch = now + 5f;
                FindLightTables();
                t0 = MatchTable(setting);
            }
            if (t0 >= 0) return t0;

            try
            {
                string n = "";
                var sky = setting.SkyboxMaterial; if (sky != null) n += sky.name + "|";
                var lp = setting.LightPrefab; if (lp != null) n += lp.name + "|";
                var vp = setting.VolumeProfile; if (vp != null) n += vp.name;
                if (n.IndexOf("Night", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
                if (n.IndexOf("Sunset", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Evening", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
                if (n.IndexOf("Day", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Noon", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            }
            catch { }
            return fallback;
        }

        private static int MatchTable(RoomLightSetting setting)
        {
            for (int i = _lightTables.Count - 1; i >= 0; i--)
            {
                var table = _lightTables[i];
                if (table == null) { _lightTables.RemoveAt(i); continue; }
                for (int t = 0; t < 3; t++)
                {
                    try
                    {
                        var s = table.GetRoomLightSetting((TimeChatterType)t);
                        if (s != null && s.Pointer == setting.Pointer) return t;
                    }
                    catch { }
                }
            }
            return -1;
        }

        private static bool IsDesktopCompanionCamera(Camera cam)
        {
            if (cam == null) return false;
            string n = cam.name;
            return !string.IsNullOrEmpty(n) && n.StartsWith("DesktopCompanion", StringComparison.Ordinal);
        }

        private static Camera ResolveMainScreenCamera()
        {
            // 1. Fast path: Camera.main if tagged & active screen camera
            try
            {
                var mc = Camera.main;
                if (mc != null && mc.isActiveAndEnabled && mc.targetTexture == null && !IsDesktopCompanionCamera(mc)) return mc;
            }
            catch { }

            // 2. Gogh's GlobalCamera is Untagged (Camera.main returns null!). Scan active screen cameras.
            try
            {
                var all = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Camera>(), FindObjectsSortMode.None);
                if (all != null)
                {
                    Camera bestBase = null;
                    float bestDepth = float.NegativeInfinity;
                    Camera anyFallback = null;
                    for (int i = 0; i < all.Length; i++)
                    {
                        var cam = all[i] != null ? all[i].TryCast<Camera>() : null;
                        if (cam == null || !cam.isActiveAndEnabled || cam.targetTexture != null) continue;
                        if (cam.cameraType != CameraType.Game) continue;
                        if (IsDesktopCompanionCamera(cam)) continue;

                        if (string.Equals(cam.name, "GlobalCamera", StringComparison.Ordinal))
                            return cam;

                        bool isOverlay = false;
                        try
                        {
                            var uac = cam.GetComponent(Il2CppType.Of<UniversalAdditionalCameraData>())?.TryCast<UniversalAdditionalCameraData>();
                            if (uac != null && uac.renderType == CameraRenderType.Overlay) isOverlay = true;
                        }
                        catch { }

                        if (!isOverlay && cam.depth >= bestDepth)
                        {
                            bestDepth = cam.depth;
                            bestBase = cam;
                        }
                        if (anyFallback == null) anyFallback = cam;
                    }
                    if (bestBase != null) return bestBase;
                    if (anyFallback != null) return anyFallback;
                }
            }
            catch (Exception ex) { Once("camscan", ex); }
            return null;
        }

        private static void UpdateCamera(float now)
        {
            bool camInvalid = MainCamera != null && (!MainCamera.isActiveAndEnabled || MainCamera.targetTexture != null || IsDesktopCompanionCamera(MainCamera));
            if (camInvalid || now >= _nextCamSearch)
            {
                _nextCamSearch = now + 0.5f;
                Camera cam = ResolveMainScreenCamera();
                int id = cam != null ? cam.GetInstanceID() : 0;
                if (id != MainCameraId)
                {
                    ReleasePostForce();
                    MainCamera = cam;
                    MainCameraId = id;
                    _camData = null;
                    if (cam != null)
                        MelonLogger.Msg($"[AgyEnv] MainCamera -> '{cam.name}' (id={id}, depth={cam.depth:F0})");
                    try
                    {
                        if (cam != null)
                        {
                            var c = cam.GetComponent(Il2CppType.Of<UniversalAdditionalCameraData>());
                            _camData = c != null ? c.TryCast<UniversalAdditionalCameraData>() : null;
                        }
                    }
                    catch (Exception ex) { Once("camdata", ex); }
                }
            }

            try
            {
                if (_camData != null && AgyTuning.UsePost && !_postBroken)
                {
                    if (!_camData.renderPostProcessing)
                    {
                        _camData.renderPostProcessing = true;
                        _postForced = true;
                    }
                }
                else ReleasePostForce();
            }
            catch (Exception ex) { Once("campost", ex); }
        }

        private static void ReleasePostForce()
        {
            if (!_postForced) return;
            _postForced = false;
            try { if (_camData != null) _camData.renderPostProcessing = false; } catch { }
        }

        private static bool IsRoomFloodLight(Light l)
        {
            if (l == null || l.type == LightType.Directional) return false;
            if (l.range >= 14.0f) return true;
            string n = l.name ?? "";
            return string.Equals(n, "Room_Light", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, "Point Light_Floor", StringComparison.OrdinalIgnoreCase);
        }

        // ================================================================== Lights
        private static void TickLights(float now, bool forced)
        {
            if (forced || now >= _nextLightScan)
            {
                _nextLightScan = now + 2f;
                _roomOffRefs.Clear();
                var all = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Light>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        var o = all[i];
                        if (o == null) continue;
                        var l = o.TryCast<Light>();
                        if (l == null) continue;
                        int id = o.GetInstanceID();
                        if (l.gameObject != null && (l.gameObject.name.StartsWith("AGY_", StringComparison.Ordinal) || AgyRenderManager.IsManagedLampLight(id))) continue;

                        // Read the game's own artist-tuned RoomLightOFF sibling values ONLY when inactive (so RoomLightON is currently active)
                        string pn = l.transform.parent != null ? (l.transform.parent.name ?? "") : "";
                        if (string.Equals(pn, "RoomLightOFF", StringComparison.OrdinalIgnoreCase) && !l.gameObject.activeInHierarchy)
                        {
                            _roomOffRefs[l.name ?? ""] = (l.color, l.intensity);
                            continue;
                        }

                        if (!l.gameObject.activeInHierarchy) continue;
                        if (_lights.TryGetValue(id, out var known)) { known.RoomOff = string.Equals(pn, "RoomLightOFF", StringComparison.OrdinalIgnoreCase); continue; }
                        _lights[id] = new LightRec
                        {
                            L = l,
                            FirstSeen = now,
                            Directional = l.type == LightType.Directional,
                            RoomOff = string.Equals(pn, "RoomLightOFF", StringComparison.OrdinalIgnoreCase)
                        };
                    }
                }
                _hasRoomOffRefs = _roomOffRefs.Count > 0;
                _dead.Clear();
                foreach (var kv in _lights)
                {
                    if (kv.Value.L == null || AgyRenderManager.IsManagedLampLight(kv.Key)) _dead.Add(kv.Key);
                }
                for (int i = 0; i < _dead.Count; i++) _lights.Remove(_dead[i]);
            }

            Light sun = null;
            int sunId = 0;
            float best = -1f;
            int detectedMask = 0;
            _dead.Clear();
            foreach (var kv in _lights)
            {
                var r = kv.Value;
                try
                {
                    Color c = r.L.color;
                    float it = r.L.intensity;
                    if (!r.Written || !Approx(c, r.WColor)) r.GColor = c;
                    if (!r.Written || !Approx(it, r.WInt)) r.GInt = it;
                    if (!r.Directional && r.L.isActiveAndEnabled && IsRoomFloodLight(r.L))
                        detectedMask |= r.L.cullingMask;
                    if (r.Directional)
                    {
                        float ss = r.L.shadowStrength;
                        Quaternion q = r.L.transform.rotation;
                        if (!r.Written || !Approx(ss, r.WShadow)) r.GShadow = ss;
                        if (!r.RotWritten || !Approx(q, r.WRot)) r.GRot = q;
                        // Exclude character-only (0x44400) and UI modal overlay (0x100000) directional lights from sun selection
                        bool isNonWorldDir = (r.L.cullingMask & ~0x144400) == 0;
                        if (!isNonWorldDir && r.GInt > best && r.L.isActiveAndEnabled) { best = r.GInt; sun = r.L; sunId = kv.Key; }
                    }
                }
                catch { _dead.Add(kv.Key); }
            }
            for (int i = 0; i < _dead.Count; i++) _lights.Remove(_dead[i]);
            if (detectedMask != 0)
            {
                // Keep furniture + floor layers, explicitly exclude Avatar(10), Buddy(14), SnapAvatar(18), ModalOverlay(20)
                int cleaned = detectedMask & ~0x144400;
                if (cleaned != 0) RoomLightMask = cleaned;
            }

            _sunId = sunId;
            Sun = sun;
            SunCastsShadows = sun != null && sun.shadows != LightShadows.None;

            if (!AgyTuning.UseLights && !AgyTuning.UseShadows && !AgyTuning.UseHeroSunAngle)
            {
                RestoreLights();
                ActiveCelestialDir = sun != null ? (-sun.transform.forward).normalized : AgyPresets.Current.FallbackSunDir;
                return;
            }

            var md = AgyPresets.Current;
            bool outdoor = AgyRenderManager.Outdoor;
            bool hasSea = AgyRenderManager.HasSea;
            float blend = AgyTuning.UseLights ? Mathf.Clamp01(AgyTuning.LightingBlend) * (outdoor ? 1.0f : 0.35f) : 0f;

            foreach (var kv in _lights)
            {
                var r = kv.Value;
                if (!r.Written && now - r.FirstSeen < 0.20f) continue;

                Color tc = r.GColor;
                float ti = r.GInt;
                float ts = r.GShadow;
                Quaternion tq = r.GRot;
                bool wantRot = false;

                bool alreadyRoomOff = r.RoomOff;

                // The game's own light colours and directions are its colour design: they are kept.
                // The only lighting change is at night in rooms whose fill is flat-bright (so nothing can read as
                // dark or lit): there the shadowless flood lights are scaled down by NightFill, the same factor
                // applied to ambient. Rooms that are already dark at night get NightFill = 1 and are left alone.
                if (kv.Key == sunId)
                {
                    if (AgyTuning.UseShadows)
                        ts = Mathf.Lerp(r.GShadow, Mathf.Max(r.GShadow, md.ShadowStr), outdoor ? 0.90f : 0.75f);
                    // Moonlight shadows stay soft; rain takes the sun down to an overcast level and greys it.
                    if (md.IsNight > 0.5f) ts = r.GShadow;
                    if (AgyTuning.UseLights && outdoor && md.Rain > 0.01f && md.IsNight < 0.5f)
                    {
                        float rk = Mathf.Clamp01(md.Rain);
                        float lum = tc.r * 0.2126f + tc.g * 0.7152f + tc.b * 0.0722f;
                        tc = Color.Lerp(tc, new Color(lum * 0.92f, lum * 0.97f, lum * 1.06f, tc.a), 0.70f * rk);
                        ti = r.GInt * Mathf.Lerp(1f, 0.58f, rk);
                    }
                    // Under a rain sky nothing casts a crisp shadow.
                    if (AgyTuning.UseShadows && md.Rain > 0.01f) ts = Mathf.Min(ts, Mathf.Lerp(1f, 0.38f, Mathf.Clamp01(md.Rain)));
                    // (The key light is never turned. By a sea the sky's sun stands over the water, where the room's own
                    //  sky paints it, but the light and its shadows stay the game's: turned to the low sun, a sunset beach
                    //  lost half its light and the shade of its trees.)
                }
                else if (!r.Directional && AgyTuning.UseLights && IsRoomFloodLight(r.L))
                {
                    ti = r.GInt * NightFill;
                }

                try
                {
                    if (!Approx(r.L.color, tc)) r.L.color = tc;
                    if (!Approx(r.L.intensity, ti)) r.L.intensity = ti;
                    if (r.Directional)
                    {
                        if (!Approx(r.L.shadowStrength, ts)) r.L.shadowStrength = ts;
                        if (wantRot)
                        {
                            if (!Approx(r.L.transform.rotation, tq)) r.L.transform.rotation = tq;
                            r.WRot = tq;
                            r.RotWritten = true;
                        }
                        else if (r.RotWritten)
                        {
                            if (Approx(r.L.transform.rotation, r.WRot)) r.L.transform.rotation = r.GRot;
                            r.RotWritten = false;
                        }
                    }
                }
                catch { }
                r.WColor = tc; r.WInt = ti; r.WShadow = ts; r.Written = true;
            }

            if (AgyTuning.UseHeroSunAngle && hasSea)
            {
                ActiveCelestialDir = md.FallbackSunDir;
            }
            else if (sun != null)
            {
                var f = sun.transform.forward;
                Vector3 dir = new Vector3(-f.x, -f.y, -f.z);
                if (dir.sqrMagnitude > 0.001f) ActiveCelestialDir = dir.normalized;
                else ActiveCelestialDir = md.FallbackSunDir;
            }
            else
            {
                ActiveCelestialDir = md.FallbackSunDir;
            }
        }

        private static void RestoreLights()
        {
            foreach (var kv in _lights)
            {
                var r = kv.Value;
                try
                {
                    if (r.L == null) continue;
                    if (r.Written)
                    {
                        if (Approx(r.L.color, r.WColor)) r.L.color = r.GColor;
                        if (Approx(r.L.intensity, r.WInt)) r.L.intensity = r.GInt;
                        if (r.Directional && Approx(r.L.shadowStrength, r.WShadow)) r.L.shadowStrength = r.GShadow;
                        r.Written = false;
                    }
                    if (r.RotWritten && r.Directional)
                    {
                        if (Approx(r.L.transform.rotation, r.WRot)) r.L.transform.rotation = r.GRot;
                        r.RotWritten = false;
                    }
                }
                catch { }
            }
        }

        // ================================================================== Ambient
        private static void TickAmbient()
        {
            if (MainCamera == null) return;
            var mode = RenderSettings.ambientMode;
            var sky = RenderSettings.ambientSkyColor;
            var eq = RenderSettings.ambientEquatorColor;
            var gnd = RenderSettings.ambientGroundColor;
            float inten = RenderSettings.ambientIntensity;

            if (!_ambWritten || mode != _wAmbMode) _gAmbMode = mode;
            if (!_ambWritten || !Approx(sky, _wAmbSky)) _gAmbSky = sky;
            if (!_ambWritten || !Approx(eq, _wAmbEq)) _gAmbEq = eq;
            if (!_ambWritten || !Approx(gnd, _wAmbGnd)) _gAmbGnd = gnd;
            if (!_ambWritten || !Approx(inten, _wAmbInt)) _gAmbInt = inten;

            if (!AgyTuning.UseLights)
            {
                NightFill = 1f;
                RestoreAmbient();
                return;
            }

            var md = AgyPresets.Current;
            float origAmbLum = _gAmbMode == AmbientMode.Flat ? Luma(_gAmbSky) : (_gAmbMode == AmbientMode.Skybox ? 0.25f * _gAmbInt : Luma(_gAmbEq));
            // Night only: a room whose ambient is brighter than a moonlit level is pulled toward it (never below 45%),
            // so lamps and shadows have something to stand out against. Hue is the game's.
            float fill = 1f;
            if (md.IsNight > 0.5f && origAmbLum > NightAmbTarget)
                fill = 1f;   // the game's own night level is kept: lamps are added on top of it
            fill = Mathf.Lerp(1f, fill, md.IsNight) * Mathf.Clamp(AgyTuning.RoomFillScale, 0.25f, 1.6f);
            NightFill = fill;

            AmbientMode tm = _gAmbMode;
            Color ts = _gAmbSky, te = _gAmbEq, tg = _gAmbGnd;
            float ti = _gAmbInt;
            if (tm == AmbientMode.Skybox) ti = _gAmbInt * fill;
            else
            {
                ts = new Color(_gAmbSky.r * fill, _gAmbSky.g * fill, _gAmbSky.b * fill, _gAmbSky.a);
                te = new Color(_gAmbEq.r * fill, _gAmbEq.g * fill, _gAmbEq.b * fill, _gAmbEq.a);
                tg = new Color(_gAmbGnd.r * fill, _gAmbGnd.g * fill, _gAmbGnd.b * fill, _gAmbGnd.a);
            }

            // Under rain clouds by day the fill light is grey sky light, not the clear-weather tint.
            float rainK = Mathf.Clamp01(md.Rain) * (1f - Mathf.Clamp01(md.IsNight));
            if (rainK > 0.01f && tm != AmbientMode.Skybox && AgyRenderManager.HasSky)
            {
                ts = RainGrey(ts, rainK); te = RainGrey(te, rainK); tg = RainGrey(tg, rainK);
            }

            if (mode != tm) RenderSettings.ambientMode = tm;
            if (!Approx(sky, ts)) RenderSettings.ambientSkyColor = ts;
            if (!Approx(eq, te)) RenderSettings.ambientEquatorColor = te;
            if (!Approx(gnd, tg)) RenderSettings.ambientGroundColor = tg;
            if (!Approx(inten, ti)) RenderSettings.ambientIntensity = ti;

            _wAmbMode = tm; _wAmbSky = ts; _wAmbEq = te; _wAmbGnd = tg; _wAmbInt = ti;
            _ambWritten = true;
        }

        public static void AppendEnvDiagnostics(System.Text.StringBuilder sb)
        {
            sb.AppendLine($"MainCamera: {(MainCamera != null ? $"'{MainCamera.name}' id={MainCameraId} pos={MainCamera.transform.position:F2} fov={MainCamera.fieldOfView:F1} post={(_camData != null && _camData.renderPostProcessing)}" : "NULL")}");
            sb.AppendLine($"Mood: {AgyPresets.Current.Name} (TimeOfDay={TimeOfDay}, Raining={Raining}, Override={AgyTuning.ProfileOverride})");
            sb.AppendLine($"RoomLightMask: 0x{RoomLightMask:X} | RoomLightOFF_Refs={(_hasRoomOffRefs ? _roomOffRefs.Count : 0)}");
            sb.AppendLine($"Ambient Orig: mode={_gAmbMode} int={_gAmbInt:F2} sky={_gAmbSky} eq={_gAmbEq} gnd={_gAmbGnd}");
            sb.AppendLine($"Ambient Cur : mode={RenderSettings.ambientMode} int={RenderSettings.ambientIntensity:F2} sky={RenderSettings.ambientSkyColor} eq={RenderSettings.ambientEquatorColor} gnd={RenderSettings.ambientGroundColor}");
            try { if (_urp != null) sb.AppendLine($"URP lights: perObject={_urp.m_AdditionalLightsPerObjectLimit} mode={_urp.m_AdditionalLightsRenderingMode} addShadows={_urp.m_AdditionalLightShadowsSupported} addShadowRes={_urp.m_AdditionalLightsShadowmapResolution} (game: perObject={_gAddLimit} mode={_gAddMode})"); } catch (Exception ex) { sb.AppendLine("URP lights diag: " + ex.Message); }
            sb.AppendLine($"GameGrade: {LastGradeSummary} | VolEnabled={(_vol != null && _vol.enabled)}");
            try
            {
                var gv = _view != null ? _view._volume : null;
                var gp = gv != null ? gv.sharedProfile : null;
                sb.Append("GameVolume: " + (gv != null ? ("en=" + gv.enabled + " w=" + gv.weight.ToString("F2") + " pri=" + gv.priority.ToString("F1") + " profile='" + (gp != null ? gp.name : "null") + "' comps=") : "null"));
                if (gp != null && gp.components != null)
                    for (int i = 0; i < gp.components.Count; i++) { var c = gp.components[i]; if (c != null) sb.Append(c.GetIl2CppType().Name + (c.active ? "" : "(off)") + " "); }
                sb.AppendLine();
                var stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
                if (stack != null)
                {
                    var b = stack.GetComponent(Il2CppType.Of<Bloom>())?.TryCast<Bloom>();
                    var tmn = stack.GetComponent(Il2CppType.Of<Tonemapping>())?.TryCast<Tonemapping>();
                    var cad = stack.GetComponent(Il2CppType.Of<ColorAdjustments>())?.TryCast<ColorAdjustments>();
                    var vg = stack.GetComponent(Il2CppType.Of<Vignette>())?.TryCast<Vignette>();
                    if (b != null) sb.AppendLine($"Stack Bloom: int={b.intensity.value:F2} thr={b.threshold.value:F2} scatter={b.scatter.value:F2} active={b.IsActive()}");
                    if (tmn != null) sb.AppendLine($"Stack Tonemap: {tmn.mode.value}");
                    if (cad != null) sb.AppendLine($"Stack ColorAdj: exp={cad.postExposure.value:F2} con={cad.contrast.value:F1} sat={cad.saturation.value:F1} filter={cad.colorFilter.value}");
                    if (vg != null) sb.AppendLine($"Stack Vignette: {vg.intensity.value:F2}");
                }
            }
            catch (Exception ex) { sb.AppendLine("volume diag error: " + ex.Message); }
        }

        private static void RestoreAmbient()
        {
            if (!_ambWritten) return;
            _ambWritten = false;
            try
            {
                if (RenderSettings.ambientMode == _wAmbMode) RenderSettings.ambientMode = _gAmbMode;
                if (Approx(RenderSettings.ambientSkyColor, _wAmbSky)) RenderSettings.ambientSkyColor = _gAmbSky;
                if (Approx(RenderSettings.ambientEquatorColor, _wAmbEq)) RenderSettings.ambientEquatorColor = _gAmbEq;
                if (Approx(RenderSettings.ambientGroundColor, _wAmbGnd)) RenderSettings.ambientGroundColor = _gAmbGnd;
                if (Approx(RenderSettings.ambientIntensity, _wAmbInt)) RenderSettings.ambientIntensity = _gAmbInt;
            }
            catch { }
        }

        // ================================================================== URP Shadows
        private static void TickShadows()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            var urp = rp != null ? rp.TryCast<UniversalRenderPipelineAsset>() : null;
            if (urp == null) return;
            if (_urp == null || _urp.GetInstanceID() != urp.GetInstanceID())
            {
                RestoreShadows();
                _urp = urp;
                AgyRenderManager.OnPipelineAssetChanged();
            }

            float dist = _urp.shadowDistance;
            int res = (int)_urp.m_MainLightShadowmapResolution;
            int soft = (int)_urp.m_SoftShadowQuality;
            if (!_shWritten || !Approx(dist, _wShadowDist)) _gShadowDist = dist;
            if (!_shWritten || res != _wShadowRes) _gShadowRes = res;
            if (!_shWritten || soft != _wSoft) _gSoft = soft;

            if (!AgyTuning.UseShadows)
            {
                RestoreShadows();
                return;
            }

            // Preserve the game's tight shadowDistance inside rooms so close-up pergola/vine/furniture shadows NEVER blur out!
            // Upgrade shadow map resolution to 4096 so every leaf & railing casts razor-sharp detail.
            float td = AgyRenderManager.HasSea ? Mathf.Max(_gShadowDist, 38f) : _gShadowDist;
            int tr = Mathf.Max(_gShadowRes, (int)AgyTuning.ShadowRes);
            int tsft = Mathf.Clamp((int)(AgyTuning.ShadowSoft + 0.5f), 1, 3);

            if (!Approx(dist, td)) _urp.shadowDistance = td;
            if (res != tr) _urp.m_MainLightShadowmapResolution = (UnityEngine.Rendering.Universal.ShadowResolution)tr;
            if (soft != tsft) _urp.m_SoftShadowQuality = (SoftShadowQuality)tsft;
            _wShadowDist = td; _wShadowRes = tr; _wSoft = tsft;
            _shWritten = true;

            // Lamps: let every object take the pipeline's full count of local lights, per pixel.
            try
            {
                if (!_addWritten)
                {
                    _gAddLimit = _urp.m_AdditionalLightsPerObjectLimit;
                    _gAddMode = (int)_urp.m_AdditionalLightsRenderingMode;
                    _addWritten = true;
                }
                bool lamps = AgyTuning.UseRealLights && AgyTuning.UseBulbs;
                int wantLimit = lamps ? 8 : _gAddLimit;
                int wantMode = lamps ? (int)LightRenderingMode.PerPixel : _gAddMode;
                if (_urp.m_AdditionalLightsPerObjectLimit != wantLimit) _urp.m_AdditionalLightsPerObjectLimit = wantLimit;
                if ((int)_urp.m_AdditionalLightsRenderingMode != wantMode) _urp.m_AdditionalLightsRenderingMode = (LightRenderingMode)wantMode;
            }
            catch { }
        }

        private static bool _addWritten;
        private static int _gAddLimit, _gAddMode;

        private static void RestoreShadows()
        {
            try
            {
                if (_addWritten && _urp != null)
                {
                    _urp.m_AdditionalLightsPerObjectLimit = _gAddLimit;
                    _urp.m_AdditionalLightsRenderingMode = (LightRenderingMode)_gAddMode;
                }
            }
            catch { }
            _addWritten = false;
            if (!_shWritten) return;
            _shWritten = false;
            try
            {
                if (_urp == null) return;
                if (Approx(_urp.shadowDistance, _wShadowDist)) _urp.shadowDistance = _gShadowDist;
                if ((int)_urp.m_MainLightShadowmapResolution == _wShadowRes)
                    _urp.m_MainLightShadowmapResolution = (UnityEngine.Rendering.Universal.ShadowResolution)_gShadowRes;
                if ((int)_urp.m_SoftShadowQuality == _wSoft)
                    _urp.m_SoftShadowQuality = (SoftShadowQuality)_gSoft;
            }
            catch { }
        }

        // ================================================================== URP Post Volume
        private static T AddComp<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add(Il2CppType.Of<T>(), false);
            if (c == null) return null;
            c.hideFlags = HideFlags.HideAndDontSave;
            return c.TryCast<T>();
        }

        private static bool EnsureVolume()
        {
            if (_postBroken) return false;
            if (_vol != null && _profile != null) return true;

            _volGo = new GameObject("AgyShaders_Volume");
            UnityEngine.Object.DontDestroyOnLoad(_volGo);
            _volGo.hideFlags = HideFlags.HideAndDontSave;

            var so = ScriptableObject.CreateInstance(Il2CppType.Of<VolumeProfile>());
            _profile = so != null ? so.TryCast<VolumeProfile>() : null;
            if (_profile == null) { _postBroken = true; return false; }
            _profile.hideFlags = HideFlags.HideAndDontSave;
            _profile.name = "AgyShaders_Profile";

            _tm = AddComp<Tonemapping>(_profile);
            _bloom = AddComp<Bloom>(_profile);
            _ca = AddComp<ColorAdjustments>(_profile);
            _smh = AddComp<ShadowsMidtonesHighlights>(_profile);
            _vig = AddComp<Vignette>(_profile);

            var comp = _volGo.AddComponent(Il2CppType.Of<Volume>());
            _vol = comp != null ? comp.TryCast<Volume>() : null;
            if (_vol == null) { _postBroken = true; return false; }
            _vol.isGlobal = true;
            _vol.weight = 1f;
            _vol.priority = 1.5f;
            _vol.sharedProfile = _profile;
            MelonLogger.Msg("[AgyEnv] URP HDR grading volume ready.");
            return true;
        }

        private static void ReadGameGrade(Volume gv)
        {
            // The game swaps in a different VolumeProfile per time of day (RoomLightSetting.VolumeProfile).
            // The view's sharedProfile is only the prefab default and must not be used as the baseline.
            VolumeProfile p = null;
            try
            {
                var setting = _view != null ? _view._currentRoomLightSetting : null;
                p = setting != null ? setting.VolumeProfile : null;
                if (p == null && gv != null) p = gv.sharedProfile;
            }
            catch { }
            IntPtr ptr = p != null ? p.Pointer : IntPtr.Zero;
            if (ptr == _gProfilePtr) return;
            _gProfilePtr = ptr;
            _gBloom = null; _gCa = null; _gVig = null;
            if (p == null) return;
            var list = p.components;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c == null || !c.active) continue;
                var bl = c.TryCast<Bloom>(); if (bl != null) { _gBloom = bl; continue; }
                var ca = c.TryCast<ColorAdjustments>(); if (ca != null) { _gCa = ca; continue; }
                var vg = c.TryCast<Vignette>(); if (vg != null) { _gVig = vg; continue; }
            }
            float bi = _gBloom != null && _gBloom.intensity.overrideState ? _gBloom.intensity.value : -1f;
            float bt = _gBloom != null && _gBloom.threshold.overrideState ? _gBloom.threshold.value : -1f;
            LastGradeSummary = $"'{p.name}' bloomInt={bi:F2} thr={bt:F2}";
            BloomInt = bi >= 0f ? bi : 0f;
            GameExposure = ReadBase(_gCa != null ? _gCa.postExposure : null, 0f);
            BloomThr = bt >= 0f ? bt : 0.9f;
            MelonLogger.Msg($"[AgyEnv] GameGrade {LastGradeSummary}");
        }

        private static float ReadBase(FloatParameter p, float fallback)
        {
            try { if (p != null && p.overrideState) return p.value; } catch { }
            return fallback;
        }

        private static void Drive(FloatParameter p, float value)
        {
            if (p == null) return;
            if (!p.overrideState) p.overrideState = true;
            if (!Approx(p.value, value)) p.value = value;
        }

        private static void TickPost()
        {
            if (!AgyTuning.UsePost)
            {
                if (_vol != null && _vol.enabled) _vol.enabled = false;
                return;
            }
            if (!EnsureVolume()) return;

            Volume gv = null;
            try
            {
                gv = _view != null ? _view._volume : null;
                if (gv != null)
                {
                    if (_volGo.layer != gv.gameObject.layer) _volGo.layer = gv.gameObject.layer;
                    float pr = gv.priority + 0.5f;
                    if (!Approx(_vol.priority, pr)) _vol.priority = pr;
                }
            }
            catch { }
            try { ReadGameGrade(gv); } catch { }

            if (!_vol.enabled) _vol.enabled = true;

            var md = AgyPresets.Current;
            bool outdoor = AgyRenderManager.Outdoor;
            float gradeScale = outdoor ? 0.85f : 0.60f;

            // Keep Gogh's untonemapped anime highlights vivid (Neutral tonemapping greys out glowing bulbs & white dresses!)
            if (_tm != null && _tm.mode.overrideState)
                _tm.mode.overrideState = false;

            // Bloom, tonemapping, contrast, saturation and vignette stay exactly as the game set them for this hour.
            if (_bloom != null)
            {
                if (_bloom.intensity.overrideState) _bloom.intensity.overrideState = false;
                if (_bloom.threshold.overrideState) _bloom.threshold.overrideState = false;
                if (_bloom.scatter.overrideState) _bloom.scatter.overrideState = false;
            }
            if (_ca != null)
            {
                if (_ca.contrast.overrideState) _ca.contrast.overrideState = false;
                if (_ca.saturation.overrideState) _ca.saturation.overrideState = false;
                // Exposure is only touched when the user moves the panel slider, and then relative to the hour's real value.
                if (Mathf.Abs(AgyTuning.ExposureOffset) > 0.001f)
                {
                    float ge = _gCa != null ? ReadBase(_gCa.postExposure, 0f) : 0f;
                    Drive(_ca.postExposure, ge + AgyTuning.ExposureOffset);
                }
                else if (_ca.postExposure.overrideState) _ca.postExposure.overrideState = false;
            }
            if (_vig != null && _vig.intensity.overrideState) _vig.intensity.overrideState = false;
            if (_smh != null)
            {
                var one = new Vector4(1f, 1f, 1f, 0f);
                var sh = Vector4.Lerp(one, md.SmhShadows, gradeScale * 0.75f);
                var mi = Vector4.Lerp(one, md.SmhMidtones, gradeScale * 0.75f);
                var hi = Vector4.Lerp(one, md.SmhHighlights, gradeScale * 0.75f);
                if (!_smh.shadows.overrideState) _smh.shadows.overrideState = true;
                if (!_smh.midtones.overrideState) _smh.midtones.overrideState = true;
                if (!_smh.highlights.overrideState) _smh.highlights.overrideState = true;
                _smh.shadows.value = sh;
                _smh.midtones.value = mi;
                _smh.highlights.value = hi;
            }
        }

        // ---- Developer automation: drive the game's own time-of-day / rain (same calls the game makes) ----
        public static string ForceGameTime(int t)
        {
            if (_view == null) return "no view";
            var cur = _view._currentRoomLightSetting;
            FindLightTables();
            RoomLightSettingsScriptableObject table = null;
            if (cur != null)
            {
                for (int i = 0; i < _lightTables.Count && table == null; i++)
                {
                    for (int tt = 0; tt < 3; tt++)
                    {
                        try
                        {
                            var s0 = _lightTables[i].GetRoomLightSetting((TimeChatterType)tt);
                            if (s0 != null && s0.Pointer == cur.Pointer) { table = _lightTables[i]; break; }
                        }
                        catch { }
                    }
                }
            }
            if (table == null) return "no matching table (tables=" + _lightTables.Count + ")";
            var s = table.GetRoomLightSetting((TimeChatterType)t);
            if (s == null) return "null setting";
            _view.UpdateRoomEnvironment(s);
            _force = true;
            _nextLightScan = 0f;
            return "ok table=" + table.name;
        }

        public static string ForceGameRain(bool on)
        {
            if (_view == null) return "no view";
            _view._InitView_b__23_3(on);
            _force = true;
            _nextLightScan = 0f;
            return "ok rainFlag=" + _view._rainFlag;
        }

        public static string ForceRoomLight(bool on)
        {
            if (_view == null) return "no view";
            _view._InitView_b__23_0(on);
            _force = true;
            _nextLightScan = 0f;
            return "ok";
        }

        public static void RestoreAll()
        {
            RestoreLights();
            RestoreAmbient();
            RestoreShadows();
            ReleasePostForce();
            try { if (_vol != null) _vol.enabled = false; } catch { }
            AgyRenderManager.RestoreAll();
        }
    }
}

