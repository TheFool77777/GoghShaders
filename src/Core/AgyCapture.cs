using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using GoghShaders.UI;
using Il2CppInterop.Runtime;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace GoghShaders.Core
{
    internal static class AgyCapture
    {
        public static bool Running => _stage != 0;
        public static string LastStatus { get; private set; } = "";

        private static int _stage;
        private static int _waitFrames;
        private static int _metricTries;
        private static bool _savedModOn;
        private static bool _savedPanel;
        private static string _dir;

        public static void StartAB()
        {
            if (_stage != 0) return;
            try
            {
                string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                _dir = Path.Combine(MelonEnvironment.UserDataDirectory, "GoghShaders", "captures", ts);
                Directory.CreateDirectory(_dir);
                _savedModOn = ShadersMod.ModOn;
                _savedPanel = Panel.Visible;
                Panel.Visible = false;
                ShadersMod.SetModOn(false);
                _stage = 1;
                _waitFrames = 4;
                _metricTries = 0;
                LastStatus = "Capturing OFF...";
                MelonLogger.Msg($"[AgyCapture] Started A/B capture -> {_dir}");
            }
            catch (Exception ex)
            {
                _stage = 0;
                LastStatus = "Capture failed";
                MelonLogger.Warning($"[AgyCapture] Start failed: {ex.Message}");
            }
        }

        public static void Tick()
        {
            if (_stage == 0) return;
            if (_waitFrames > 0) { _waitFrames--; return; }

            try
            {
                switch (_stage)
                {
                    case 1:
                        ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "off.png"));
                        _stage = 2;
                        _waitFrames = 3;
                        break;

                    case 2:
                        ShadersMod.SetModOn(true);
                        AgyEnvController.RequestRefresh();
                        AgyRenderManager.OnStateChanged();
                        _stage = 3;
                        _waitFrames = 28; // ~0.45s so smooth 0.35s light fade-in & atmosphere pass settle cleanly
                        break;

                    case 3:
                        ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "on.png"));
                        WriteStateFile(Path.Combine(_dir, "state.txt"));
                        _stage = 4;
                        _waitFrames = 4;
                        break;

                    case 4:
                        ShadersMod.SetModOn(_savedModOn);
                        Panel.Visible = _savedPanel;
                        _stage = 5;
                        _waitFrames = 10;
                        _metricTries = 0;
                        break;

                    case 5:
                        string offPath = Path.Combine(_dir, "off.png");
                        string onPath = Path.Combine(_dir, "on.png");
                        _metricTries++;
                        if (TryAppendLuminanceMetrics(offPath, onPath, Path.Combine(_dir, "state.txt")) || _metricTries >= 12)
                        {
                            _stage = 0;
                            LastStatus = "Saved: " + Path.GetFileName(_dir);
                            MelonLogger.Msg($"[AgyCapture] Complete -> {_dir}");
                        }
                        else
                        {
                            _waitFrames = 10;
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                _stage = 0;
                Panel.Visible = _savedPanel;
                ShadersMod.SetModOn(_savedModOn);
                LastStatus = "Capture error";
                MelonLogger.Warning($"[AgyCapture] Tick failed: {ex.Message}");
            }
        }

        private struct ImgMetrics
        {
            public double AllLuma, SkyLuma, MidLuma, FgLuma;
            public int FgP10, FgP50, FgP90;
            public double BlownPct;
        }

        private static bool TryAppendLuminanceMetrics(string offPath, string onPath, string statePath)
        {
            if (!File.Exists(offPath) || !File.Exists(onPath)) return false;
            try
            {
                if (!TryAnalyzePng(offPath, out var offM) || !TryAnalyzePng(onPath, out var onM)) return false;
                var sb = new StringBuilder(512);
                sb.AppendLine();
                sb.AppendLine("=== A/B LUMINANCE METRICS (sRGB 0-255) ===");
                sb.AppendLine($"Overall Luma : off={offM.AllLuma:F1} -> on={onM.AllLuma:F1} (ratio={(onM.AllLuma / Math.Max(offM.AllLuma, 0.1)):F2}x)");
                sb.AppendLine($"Sky/Top 25%  : off={offM.SkyLuma:F1} -> on={onM.SkyLuma:F1} (ratio={(onM.SkyLuma / Math.Max(offM.SkyLuma, 0.1)):F2}x)");
                sb.AppendLine($"Mid 25%-50%  : off={offM.MidLuma:F1} -> on={onM.MidLuma:F1} (ratio={(onM.MidLuma / Math.Max(offM.MidLuma, 0.1)):F2}x)");
                sb.AppendLine($"Fg  50%-90%  : off={offM.FgLuma:F1} -> on={onM.FgLuma:F1} (ratio={(onM.FgLuma / Math.Max(offM.FgLuma, 0.1)):F2}x)");
                double offC = offM.FgP90 / Math.Max((double)offM.FgP10, 1.0);
                double onC = onM.FgP90 / Math.Max((double)onM.FgP10, 1.0);
                sb.AppendLine($"Fg Depth     : off P10/P50/P90={offM.FgP10}/{offM.FgP50}/{offM.FgP90} (contrast={offC:F2}x) -> on={onM.FgP10}/{onM.FgP50}/{onM.FgP90} (contrast={onC:F2}x)");
                sb.AppendLine($"Blown (>=245): off={offM.BlownPct:F2}% -> on={onM.BlownPct:F2}%");
                File.AppendAllText(statePath, sb.ToString());
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static int ReadBE32(byte[] buf, int o) =>
            (buf[o] << 24) | (buf[o + 1] << 16) | (buf[o + 2] << 8) | buf[o + 3];

        private static byte Paeth(byte a, byte b, byte c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
        }

        private static bool TryAnalyzePng(string path, out ImgMetrics m)
        {
            m = default;
            byte[] data;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (fs.Length < 64) return false;
                data = new byte[fs.Length];
                int read = 0;
                while (read < data.Length)
                {
                    int n = fs.Read(data, read, data.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
            }
            if (data.Length < 33 || data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71) return false;

            int width = 0, height = 0, bpp = 0;
            using var idat = new MemoryStream(data.Length);
            int pos = 8;
            while (pos + 12 <= data.Length)
            {
                int len = ReadBE32(data, pos);
                if (len < 0 || pos + 12 + len > data.Length) return false;
                uint type = (uint)ReadBE32(data, pos + 4);
                int cStart = pos + 8;
                if (type == 0x49484452u && len >= 13) // IHDR
                {
                    width = ReadBE32(data, cStart);
                    height = ReadBE32(data, cStart + 4);
                    byte depth = data[cStart + 8];
                    byte ctype = data[cStart + 9];
                    byte interlace = data[cStart + 12];
                    if (depth != 8 || interlace != 0 || (ctype != 2 && ctype != 6)) return false;
                    bpp = ctype == 6 ? 4 : 3;
                }
                else if (type == 0x49444154u) // IDAT
                {
                    idat.Write(data, cStart, len);
                }
                else if (type == 0x49454E44u) // IEND
                {
                    break;
                }
                pos = cStart + len + 4;
            }
            if (width <= 0 || height <= 0 || bpp == 0 || idat.Length == 0) return false;

            idat.Position = 0;
            int stride = width * bpp;
            var prev = new byte[stride];
            var cur = new byte[stride];
            var fgHist = new int[256];
            double sumAll = 0, sumSky = 0, sumMid = 0, sumFg = 0;
            long cntAll = 0, cntSky = 0, cntMid = 0, cntFg = 0, cntMidArea = 0, cntBlown = 0;
            int ySky = height / 4;
            int yMid = height / 2;
            int yFgEnd = (height * 9) / 10;
            int yUiTop = (height * 12) / 100;
            int yUiBot = (height * 88) / 100;

            using var zs = new ZLibStream(idat, CompressionMode.Decompress);
            for (int y = 0; y < height; y++)
            {
                int f = zs.ReadByte();
                if (f < 0) return false;
                int got = 0;
                while (got < stride)
                {
                    int n = zs.Read(cur, got, stride - got);
                    if (n <= 0) return false;
                    got += n;
                }
                switch (f)
                {
                    case 1:
                        for (int i = bpp; i < stride; i++) cur[i] = (byte)(cur[i] + cur[i - bpp]);
                        break;
                    case 2:
                        for (int i = 0; i < stride; i++) cur[i] = (byte)(cur[i] + prev[i]);
                        break;
                    case 3:
                        for (int i = 0; i < stride; i++)
                        {
                            int a = i >= bpp ? cur[i - bpp] : 0;
                            cur[i] = (byte)(cur[i] + ((a + prev[i]) >> 1));
                        }
                        break;
                    case 4:
                        for (int i = 0; i < stride; i++)
                        {
                            byte a = i >= bpp ? cur[i - bpp] : (byte)0;
                            byte b = prev[i];
                            byte c = i >= bpp ? prev[i - bpp] : (byte)0;
                            cur[i] = (byte)(cur[i] + Paeth(a, b, c));
                        }
                        break;
                }

                if ((y & 3) == 0)
                {
                    for (int x = 0; x < width; x += 4)
                    {
                        int o = x * bpp;
                        byte r = cur[o], g = cur[o + 1], b = cur[o + 2];
                        double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                        sumAll += lum; cntAll++;
                        if (y < ySky) { sumSky += lum; cntSky++; }
                        else if (y < yMid) { sumMid += lum; cntMid++; }
                        else if (y < yFgEnd)
                        {
                            sumFg += lum; cntFg++;
                            int bin = (int)Math.Clamp(Math.Round(lum), 0, 255);
                            fgHist[bin]++;
                        }
                        if (y >= yUiTop && y < yUiBot)
                        {
                            cntMidArea++;
                            if (r >= 245 || g >= 245 || b >= 245) cntBlown++;
                        }
                    }
                }
                var tmp = prev; prev = cur; cur = tmp;
            }

            m.AllLuma = sumAll / Math.Max(cntAll, 1);
            m.SkyLuma = sumSky / Math.Max(cntSky, 1);
            m.MidLuma = sumMid / Math.Max(cntMid, 1);
            m.FgLuma = sumFg / Math.Max(cntFg, 1);
            m.BlownPct = 100.0 * cntBlown / Math.Max(cntMidArea, 1);
            m.FgP10 = Percentile(fgHist, cntFg, 0.10);
            m.FgP50 = Percentile(fgHist, cntFg, 0.50);
            m.FgP90 = Percentile(fgHist, cntFg, 0.90);
            return true;
        }

        private static int Percentile(int[] hist, long total, double q)
        {
            if (total <= 0) return 0;
            long target = (long)(total * q);
            long acc = 0;
            for (int i = 0; i < 256; i++)
            {
                acc += hist[i];
                if (acc >= target) return i;
            }
            return 255;
        }

        internal static void WriteStateFile(string path)
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine($"GoghShaders {ShadersMod.Version} A/B Capture Diagnostics");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();
            sb.AppendLine("=== ENVIRONMENT ===");
            AgyEnvController.AppendEnvDiagnostics(sb);
            sb.AppendLine();
            sb.AppendLine("=== RENDERER & LAMPS ===");
            AgyRenderManager.AppendRenderDiagnostics(sb);
            sb.AppendLine();
            try
            {
                var cd = AgyEnvController.ActiveCelestialDir; var fd = AgyPresets.Current.FallbackSunDir; var sn = AgyEnvController.Sun;
                sb.AppendLine($"Celestial: skyDir=({cd.x:F3}, {cd.y:F3}, {cd.z:F3}) presetDir=({fd.x:F3}, {fd.y:F3}, {fd.z:F3}) keyLight='{(sn != null ? sn.name : "none")}' presetShadowStr={AgyPresets.Current.ShadowStr:F2} presetShaftStr={AgyPresets.Current.ShaftStr:F2}");
                if (sn != null) { var kd = -sn.transform.forward; sb.AppendLine($"Celestial: keyToLight=({kd.x:F3}, {kd.y:F3}, {kd.z:F3}) angleSkyVsKey={Vector3.Angle(cd, kd):F1}deg keyShadowStrength={sn.shadowStrength:F2} keyInt={sn.intensity:F2}"); }
            }
            catch (Exception ex) { sb.AppendLine("Celestial diag: " + ex.Message); }
            sb.AppendLine();
            sb.AppendLine("=== ALL UNITY LIGHTS IN SCENE ===");
            try
            {
                var all = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<Light>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (all != null)
                {
                    sb.AppendLine($"Total Lights (incl. inactive): {all.Length}");
                    for (int i = 0; i < all.Length; i++)
                    {
                        var l = all[i] != null ? all[i].TryCast<Light>() : null;
                        if (l == null) continue;
                        string pn = l.transform.parent != null ? l.transform.parent.name + "/" : "";
                        sb.AppendLine($"  '{pn}{l.name}' act={l.gameObject.activeInHierarchy} self={l.gameObject.activeSelf} en={l.enabled} type={l.type} int={l.intensity:F2} rng={l.range:F1} mask=0x{l.cullingMask:X} shd={l.shadows} col=({l.color.r:F2},{l.color.g:F2},{l.color.b:F2}) pos={l.transform.position:F2}");
                        if (l.type == LightType.Directional) { var tf = -l.transform.forward; sb.AppendLine($"      toLight=({tf.x:F3}, {tf.y:F3}, {tf.z:F3}) elev={Mathf.Asin(Mathf.Clamp(tf.y, -1f, 1f)) * Mathf.Rad2Deg:F1}deg shadowStrength={l.shadowStrength:F2}"); }
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine($"Light dump error: {ex.Message}"); }

            File.WriteAllText(path, sb.ToString());
        }
    }
}
