using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using GoghShaders.UI;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace GoghShaders.Core
{
    /// <summary>
    /// Developer-only script runner. Does nothing unless UserData/GoghShaders/auto/cmd.txt exists.
    /// Lets a build be checked in the real game (time of day, weather, on/off screenshots, bundle hot-reload)
    /// without anyone having to click through it by hand.
    /// </summary>
    internal static class AgyAuto
    {
        private static string _dir, _cmdPath, _outDir;
        private static readonly Queue<string> _q = new Queue<string>();
        private static readonly StringBuilder _log = new StringBuilder();
        private static float _nextPoll, _waitUntil, _deadline;
        private static int _waitFrames;
        private static bool _waitRoom, _waitBundle, _waitFocus, _running;
        private static string _tag = "";
        private static string _waitScene;
        private static double _ftGpu, _ftCpu, _ftMain; private static int _ftN; private static string _ftErr;
        private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<FrameTiming> _ftArr;
        private static float _perfUntil;
        private static string _perfLabel = "";
        private static float _perfT0, _perfStart, _perfLast;
        private static int _perfN, _perfPrevTarget, _perfPrevVsync;

        private static bool _camLock;
        private static Vector3 _camPos;
        private static Quaternion _camRot;
        private static float _camFov;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Test camera: placed right before the frame is rendered, so the game's own camera rig cannot move it back.</summary>
        // The room keeps separate object groups per time of day; a forced time has to switch them like the game does.
        private static string SwitchTimeObjects(int t)
        {
            var sb = new System.Text.StringBuilder("timeobjects:");
            try
            {
                var all = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Transform>());
                string[] keys = { "Day", "Evening", "Night" };
                for (int i = 0; all != null && i < all.Length; i++)
                {
                    var tr = all[i] != null ? all[i].TryCast<Transform>() : null;
                    if (tr == null) continue;
                    string n = tr.name ?? "";
                    if (!n.StartsWith("On", StringComparison.Ordinal) || !n.EndsWith("GameObjects", StringComparison.Ordinal)) continue;
                    if (!tr.gameObject.scene.IsValid()) continue;
                    int which = n.Contains("Night") ? 2 : (n.Contains("Evening") || n.Contains("Sunset") || n.Contains("Twilight")) ? 1 : n.Contains("Day") ? 0 : -1;
                    sb.Append(" [" + n + " was=" + tr.gameObject.activeSelf + (which >= 0 ? " -> " + (which == t) : "") + "]");
                    if (which >= 0 && tr.gameObject.activeSelf != (which == t)) tr.gameObject.SetActive(which == t);
                }
            }
            catch (Exception ex) { sb.Append(" ERR " + ex.Message); }
            return sb.ToString();
        }

        private static int _capV = -1, _capT = -1;
        private static void WriteFind(string what, string path)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                var all = UnityEngine.Object.FindObjectsByType(Il2CppInterop.Runtime.Il2CppType.Of<Renderer>(), FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                bool far = what == "@far";
                for (int i = 0; all != null && i < all.Length; i++)
                {
                    var r = all[i] != null ? all[i].TryCast<Renderer>() : null;
                    if (r == null) continue;
                    var b = r.bounds;
                    string path2 = r.name; var t = r.transform.parent; int d = 0;
                    while (t != null && d++ < 4) { path2 = t.name + "/" + path2; t = t.parent; }
                    if (what.StartsWith("@at", StringComparison.Ordinal))
                    {
                        var q4 = what.Split('_'); float ax = float.Parse(q4[1], System.Globalization.CultureInfo.InvariantCulture), az = float.Parse(q4[2], System.Globalization.CultureInfo.InvariantCulture);
                        if (ax < b.min.x || ax > b.max.x || az < b.min.z || az > b.max.z || b.center.y > 1.6f || b.size.y > 1.2f) continue;
                        var mats = r.sharedMaterials; string mm = "";
                        for (int k = 0; mats != null && k < mats.Length; k++) { var mk = mats[k]; if (mk == null) continue; mm += " {" + mk.name + " q=" + mk.renderQueue + " " + (mk.shader != null ? mk.shader.name.Replace("Universal Render Pipeline/RealToon/Version 5/Default/Default", "RT") : "?") + "}"; }
                        sb.AppendLine(path2 + " L" + r.gameObject.layer + " c=" + b.center.ToString("F2") + " s=" + b.size.ToString("F2") + mm);
                        continue;
                    }
                    if (what == "@late")
                    {
                        if (b.size.x * b.size.z < 1.5f || b.center.magnitude > 14f) continue;
                        var mats = r.sharedMaterials; bool late = false; string mm = "";
                        for (int k = 0; mats != null && k < mats.Length; k++) { var mk = mats[k]; if (mk == null) continue; if (mk.renderQueue > 2450) late = true; mm += " {" + mk.name + " q=" + mk.renderQueue + " " + (mk.shader != null ? mk.shader.name : "?") + "}"; }
                        if (late) sb.AppendLine(r.name + " L" + r.gameObject.layer + " c=" + b.center.ToString("F1") + " s=" + b.size.ToString("F1") + mm);
                        continue;
                    }
                    bool hit = far ? (b.center.magnitude > 40f || b.center.y > 12f) : path2.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                    var m = r.sharedMaterial;
                    string ms = "none";
                    if (m != null)
                    {
                        ms = m.name + " [" + (m.shader != null ? m.shader.name : "?") + "] q=" + m.renderQueue;
                        foreach (var pn in new[] { "_Color", "_BaseColor", "_MainColor", "_EmissionColor", "_TintColor", "_SelfLitColor", "_HighlightColor" })
                            if (m.HasProperty(pn)) ms += " " + pn + "=" + m.GetColor(pn);
                        if (m.shader != null && m.renderQueue > 2500)
                        {
                            try
                            {
                                var sh = m.shader; int pc = sh.GetPropertyCount();
                                var rx = new System.Text.RegularExpressions.Regex("trans|cut|opac|ble|zwrite|alpha|surface|clip", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                                for (int pi = 0; pi < pc; pi++)
                                {
                                    var pt = sh.GetPropertyType(pi);
                                    if (pt != UnityEngine.Rendering.ShaderPropertyType.Float && pt != UnityEngine.Rendering.ShaderPropertyType.Range) continue;
                                    string nm = sh.GetPropertyName(pi);
                                    if (rx.IsMatch(nm)) ms += " " + nm + "=" + m.GetFloat(nm).ToString("0.##");
                                }
                                ms += " tag=" + m.GetTag("RenderType", false) + " kw=";
                                var kws = m.shaderKeywords; for (int ki = 0; kws != null && ki < kws.Length; ki++) ms += kws[ki] + ",";
                                ms += " tex=" + (m.mainTexture != null ? m.mainTexture.name : "null");
                            }
                            catch (Exception ex2) { ms += " ERR " + ex2.Message; }
                        }
                    }
                    sb.AppendLine(path2 + " | layer=" + r.gameObject.layer + " type=" + r.GetIl2CppType().Name + " center=" + b.center + " size=" + b.size + " | " + ms);
                }
            }
            catch (Exception ex) { sb.AppendLine("ERR " + ex); }
            File.WriteAllText(path, sb.ToString());
        }

        // Same locked pose for a helper camera that must match the main view.
        public static void ApplyCamPose(Camera cam)
        {
            if (!_camLock || cam == null) return;
            try { cam.transform.SetPositionAndRotation(_camPos, _camRot); if (_camFov > 1f) cam.fieldOfView = _camFov; } catch { }
        }

        public static void ApplyCam(Camera cam)
        {
            if (!_camLock || cam == null) return;
            try
            {
                if (cam.GetInstanceID() != AgyEnvController.MainCameraId) return;
                cam.transform.SetPositionAndRotation(_camPos, _camRot);
                if (_camFov > 1f) cam.fieldOfView = _camFov;
            }
            catch { }
        }

        public static void Tick(float now)
        {
            if (_dir == null)
            {
                _dir = Path.Combine(MelonEnvironment.UserDataDirectory, "GoghShaders", "auto");
                _cmdPath = Path.Combine(_dir, "cmd.txt");
                _outDir = Path.Combine(_dir, "out");
            }

            if (_camLock)
            {
                try
                {
                    var cam = AgyEnvController.MainCamera;
                    if (cam != null)
                    {
                        cam.transform.SetPositionAndRotation(_camPos, _camRot);
                        if (_camFov > 1f) cam.fieldOfView = _camFov;
                    }
                }
                catch { }
            }

            if (!_running)
            {
                if (now < _nextPoll) return;
                _nextPoll = now + 0.5f;
                try
                {
                    if (!File.Exists(_cmdPath)) return;
                    var lines = File.ReadAllLines(_cmdPath);
                    File.Delete(_cmdPath);
                    Directory.CreateDirectory(_outDir);
                    _q.Clear();
                    _log.Clear();
                    _tag = "";
                    foreach (var raw in lines)
                    {
                        var l = raw.Trim();
                        if (l.Length == 0 || l[0] == '#') continue;
                        _q.Enqueue(l);
                    }
                    _running = _q.Count > 0;
                    if (_running) MelonLogger.Msg($"[AgyAuto] script accepted ({_q.Count} commands)");
                }
                catch (Exception ex) { MelonLogger.Warning($"[AgyAuto] read failed: {ex.Message}"); }
                return;
            }

            if (_perfUntil > 0f)
            {
                // Lift this instance's frame cap for the sample window only, then put it back exactly as it was.
                float rt = Time.realtimeSinceStartup;
                if (Application.targetFrameRate != -1) Application.targetFrameRate = -1;
                if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
                if (rt >= _perfT0)
                {
                    if (_perfN == 0) { _perfStart = rt; _ftGpu = 0; _ftCpu = 0; _ftMain = 0; _ftN = 0; }
                    _perfN++; _perfLast = rt;
                    try
                    {
                        FrameTimingManager.CaptureFrameTimings();
                        if (_ftArr == null) _ftArr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<FrameTiming>(1);
                        if (FrameTimingManager.GetLatestTimings(1, _ftArr) > 0)
                        {
                            var ft = _ftArr[0];
                            if (ft.gpuFrameTime > 0.0) { _ftGpu += ft.gpuFrameTime; _ftCpu += ft.cpuFrameTime; _ftMain += ft.cpuMainThreadFrameTime; _ftN++; }
                        }
                    }
                    catch (Exception ex) { if (_ftErr == null) _ftErr = ex.GetType().Name + ": " + ex.Message; }
                }
                if (now >= _perfUntil)
                {
                    double el = _perfLast - _perfStart;
                    double fps = el > 0.01 && _perfN > 1 ? (_perfN - 1) / el : 0.0;
                    _log.AppendLine(string.Format(Inv, "perfgpu {0}: n={1} gpu={2:F2}ms cpu={3:F2}ms main={4:F2}ms err={5}", _perfLabel, _ftN, _ftN > 0 ? _ftGpu / _ftN : 0.0, _ftN > 0 ? _ftCpu / _ftN : 0.0, _ftN > 0 ? _ftMain / _ftN : 0.0, _ftErr ?? "-"));
                    _log.AppendLine(string.Format(Inv, "perf {0}: fps={1:F1} frame={2:F2}ms frames={3} interval={4}", _perfLabel, fps, fps > 0 ? 1000.0 / fps : 0.0, _perfN, UnityEngine.Rendering.OnDemandRendering.renderFrameInterval));
                    Application.targetFrameRate = _perfPrevTarget;
                    QualitySettings.vSyncCount = _perfPrevVsync;
                    _perfUntil = 0f;
                }
                else return;
            }
            if (_waitScene != null)
            {
                if (AgyAutoView.LastScene.IndexOf(_waitScene, StringComparison.OrdinalIgnoreCase) < 0 && now < _deadline) return;
                _log.AppendLine("scene: " + AgyAutoView.LastScene);
                _waitScene = null;
            }
            if (now < _waitUntil) return;
            if (_waitFrames > 0) { _waitFrames--; return; }
            if (_waitRoom)
            {
                if ((AgyEnvController.View == null || AgyEnvController.MainCamera == null) && now < _deadline) return;
                _waitRoom = false;
                _log.AppendLine($"room: view={(AgyEnvController.View != null)} cam={(AgyEnvController.MainCamera != null)} t={now:F1}");
            }
            if (_waitBundle)
            {
                if (!AgyRenderManager.BundleReady && now < _deadline) return;
                _waitBundle = false;
                _log.AppendLine($"bundle: ready={AgyRenderManager.BundleReady} state={AgyRenderManager.BundleState}");
            }
            if (_waitFocus)
            {
                if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval > 1 && now < _deadline) return;
                _waitFocus = false;
                if (UnityEngine.Rendering.OnDemandRendering.renderFrameInterval > 1) _log.AppendLine("visible: TIMEOUT (window hidden/covered, interval=" + UnityEngine.Rendering.OnDemandRendering.renderFrameInterval + ")");
            }
            if (AgyCapture.Running) return;

            if (_q.Count == 0)
            {
                _running = false;
                try { File.WriteAllText(Path.Combine(_dir, "done.txt"), _tag + "\n" + _log); } catch { }
                MelonLogger.Msg($"[AgyAuto] script done ({_tag})");
                return;
            }

            string cmd = _q.Dequeue();
            try { Exec(cmd, now); }
            catch (Exception ex) { _log.AppendLine($"ERR '{cmd}': {ex.GetType().Name}: {ex.Message}"); }
        }

        private static float F(string s) => float.Parse(s, Inv);

        private static void Exec(string line, float now)
        {
            var a = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            switch (a[0].ToLowerInvariant())
            {
                case "tag": _tag = a.Length > 1 ? a[1] : ""; break;
                case "wait": _waitUntil = now + F(a[1]); break;
                case "view": _log.AppendLine("view " + a[1] + ": " + AgyAutoView.Push(ulong.Parse(a[1], Inv))); break;
                case "waitscene": _waitScene = a[1]; _deadline = now + (a.Length > 2 ? F(a[2]) : 150f); break;
                case "perf":
                    _perfLabel = a[1]; _perfN = 0;
                    _perfPrevTarget = Application.targetFrameRate; _perfPrevVsync = QualitySettings.vSyncCount;
                    _perfT0 = Time.realtimeSinceStartup + 1.0f;
                    _perfUntil = now + (a.Length > 2 ? F(a[2]) : 6f);
                    break;
                case "frames": _waitFrames = int.Parse(a[1], Inv); break;
                case "waitroom": _waitRoom = true; _deadline = now + (a.Length > 1 ? F(a[1]) : 120f); break;
                case "waitbundle": _waitBundle = true; _deadline = now + (a.Length > 1 ? F(a[1]) : 20f); break;
                case "mod":
                    ShadersMod.SetModOn(a[1] == "1");
                    AgyEnvController.RequestRefresh();
                    AgyRenderManager.OnStateChanged();
                    break;
                case "panel": Panel.Visible = a[1] == "1"; break;
                case "time": _log.AppendLine("time " + a[1] + ": " + AgyEnvController.ForceGameTime(int.Parse(a[1], Inv))); _log.AppendLine(SwitchTimeObjects(int.Parse(a[1], Inv))); break;
                case "rain": _log.AppendLine("rain " + a[1] + ": " + AgyEnvController.ForceGameRain(a[1] == "1")); break;
                case "wxclick": _log.AppendLine("wxclick: " + AgyWeatherUi.Click(a.Length > 1 ? int.Parse(a[1], Inv) : 2) + " -> mode " + AgyWeather.Mode); break;
                case "wxui": File.WriteAllText(Path.Combine(_outDir, (a.Length > 1 ? a[1] : "weather_menu") + ".txt"), AgyWeatherUi.Dump()); _log.AppendLine("wxui"); break;
                case "weather": AgyWeather.SetMode(int.Parse(a[1], Inv)); _log.AppendLine("weather " + AgyWeather.Mode); break;
                case "roomlight": _log.AppendLine("roomlight " + a[1] + ": " + AgyEnvController.ForceRoomLight(a[1] == "1")); break;
                case "waitvisible": _waitFocus = true; _deadline = now + (a.Length > 1 ? F(a[1]) : 30f); break;
                case "mood":
                    AgyTuning.ProfileOverride = int.Parse(a[1], Inv);
                    AgyEnvController.RequestRefresh();
                    break;
                case "set": SetTuning(a); break;
                case "mset": SetMood(a); break;
                case "reload":
                    AgyRenderManager.ReloadBundle();
                    _waitBundle = true; _deadline = now + 20f; _waitUntil = now + 0.5f;
                    break;
                case "shot":
                    ScreenCapture.CaptureScreenshot(Path.Combine(_outDir, a[1] + ".png"));
                    _log.AppendLine(string.Format(Inv, "shot {0}: focused={1} interval={5} fps={2:F0} tod={3} rain={4}", a[1], Application.isFocused, 1f / Mathf.Max(Time.smoothDeltaTime, 0.0001f), AgyEnvController.TimeOfDay, AgyEnvController.Raining, UnityEngine.Rendering.OnDemandRendering.renderFrameInterval));
                    _waitFrames = 4;
                    break;
                case "uncap":
                    try
                    {
                        if (a[1] == "1") { if (_capV < 0) { _capV = QualitySettings.vSyncCount; _capT = Application.targetFrameRate; } QualitySettings.vSyncCount = 0; Application.targetFrameRate = 1000; }
                        else if (_capV >= 0) { QualitySettings.vSyncCount = _capV; Application.targetFrameRate = _capT; _capV = -1; }
                        _log.AppendLine("uncap " + a[1] + ": vsync=" + QualitySettings.vSyncCount + " target=" + Application.targetFrameRate + " (saved " + _capV + "/" + _capT + ")");
                    }
                    catch (Exception ex) { _log.AppendLine("uncap ERR " + ex.Message); }
                    break;
                case "rscale":
                    try { var u2 = AgyEnvController.Urp; _log.AppendLine("rscale: was " + u2.renderScale.ToString(Inv)); u2.renderScale = F(a[1]); }
                    catch (Exception ex) { _log.AppendLine("rscale ERR " + ex.Message); }
                    break;
                case "fplus":
                    try
                    {
                        var urpA = AgyEnvController.Urp; var lst = urpA.m_RendererDataList; int ix = urpA.m_DefaultRendererIndex; if (ix < 0 || ix >= lst.Length) ix = 0;
                        var ud = lst[ix].TryCast<UnityEngine.Rendering.Universal.UniversalRendererData>();
                        _log.AppendLine("fplus: was " + ud.m_RenderingMode + " renderers=" + lst.Length);
                        ud.m_RenderingMode = a[1] == "1" ? UnityEngine.Rendering.Universal.RenderingMode.ForwardPlus : UnityEngine.Rendering.Universal.RenderingMode.Forward;
                        ud.SetDirty();
                    }
                    catch (Exception ex) { _log.AppendLine("fplus ERR " + ex.Message); }
                    break;
                case "rq":
                case "hide":
                    {
                        var allR = UnityEngine.Object.FindObjectsByType(Il2CppInterop.Runtime.Il2CppType.Of<Renderer>(), FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                        int cnt = 0;
                        for (int ri = 0; allR != null && ri < allR.Length; ri++)
                        {
                            var rr = allR[ri] != null ? allR[ri].TryCast<Renderer>() : null;
                            if (rr == null) continue;
                            if (a[0] == "hide") { if (rr.name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0) { rr.enabled = a[2] != "1"; cnt++; } continue; }
                            var ms2 = rr.sharedMaterials;
                            for (int k = 0; ms2 != null && k < ms2.Length; k++)
                            {
                                var mk = ms2[k]; if (mk == null || mk.name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) < 0) continue;
                                mk.renderQueue = int.Parse(a[2], Inv);
                                if (a.Length > 3 && mk.HasProperty("_ZWrite")) mk.SetFloat(Sid.PZWrite, F(a[3]));
                                cnt++;
                            }
                        }
                        _log.AppendLine(a[0] + " " + a[1] + ": " + cnt);
                    }
                    break;
                case "find":
                    WriteFind(a[1], Path.Combine(_outDir, "find_" + a[1].Replace("@", "") + ".txt"));
                    break;
                case "halo": _log.AppendLine("halo avg per tile: " + AgyRenderManager.HaloTileAvg.ToString("F1", Inv) + " of " + AgyRenderManager.ActiveShaderLightCount); break;
                case "fx": File.WriteAllText(Path.Combine(_outDir, a[1] + ".txt"), AgyRenderManager.DumpFx()); break;
                case "state":
                    AgyCapture.WriteStateFile(Path.Combine(_outDir, a[1] + ".txt"));
                    break;
                case "cam":
                    if (a[1] == "off") { _camLock = false; break; }
                    if (a[1] == "get")
                    {
                        var c = AgyEnvController.MainCamera;
                        if (c != null)
                        {
                            var e = c.transform.eulerAngles; var p = c.transform.position;
                            _log.AppendLine(string.Format(Inv, "cam {0:F3} {1:F3} {2:F3} {3:F2} {4:F2} {5:F1}", p.x, p.y, p.z, e.x, e.y, c.fieldOfView));
                        }
                        break;
                    }
                    _camPos = new Vector3(F(a[1]), F(a[2]), F(a[3]));
                    _camRot = Quaternion.Euler(F(a[4]), F(a[5]), 0f);
                    _camFov = a.Length > 6 ? F(a[6]) : 0f;
                    _camLock = true;
                    break;
                case "quit":
                    try { File.WriteAllText(Path.Combine(_dir, "done.txt"), _tag + "\n" + _log + "quit\n"); } catch { }
                    Application.Quit();
                    break;
                default: _log.AppendLine("unknown: " + line); break;
            }
        }

        private static void SetTuning(string[] a)
        {
            var f = typeof(AgyTuning).GetField(a[1], BindingFlags.Public | BindingFlags.Static);
            if (f == null) { _log.AppendLine("set: no field " + a[1]); return; }
            if (f.FieldType == typeof(bool)) f.SetValue(null, a[2] == "1" || a[2].Equals("true", StringComparison.OrdinalIgnoreCase));
            else if (f.FieldType == typeof(int)) f.SetValue(null, int.Parse(a[2], Inv));
            else f.SetValue(null, F(a[2]));
            AgyEnvController.RequestRefresh();
            AgyRenderManager.OnStateChanged();
        }

        private static void SetMood(string[] a)
        {
            var f = typeof(AgyMood).GetField(a[2], BindingFlags.Public | BindingFlags.Instance);
            if (f == null) { _log.AppendLine("mset: no field " + a[2]); return; }
            object v;
            if (f.FieldType == typeof(float)) v = F(a[3]);
            else if (f.FieldType == typeof(Color)) v = new Color(F(a[3]), F(a[4]), F(a[5]), a.Length > 6 ? F(a[6]) : 1f);
            else if (f.FieldType == typeof(Vector3)) v = new Vector3(F(a[3]), F(a[4]), F(a[5]));
            else if (f.FieldType == typeof(Vector4)) v = new Vector4(F(a[3]), F(a[4]), F(a[5]), a.Length > 6 ? F(a[6]) : 0f);
            else { _log.AppendLine("mset: type " + f.FieldType.Name); return; }

            int from = 0, to = AgyPresets.All.Length - 1;
            if (a[1] != "all") from = to = int.Parse(a[1], Inv);
            for (int i = from; i <= to; i++)
            {
                object boxed = AgyPresets.All[i];
                f.SetValue(boxed, v);
                AgyPresets.All[i] = (AgyMood)boxed;
            }
            AgyEnvController.RequestRefresh();
        }
    }
}
