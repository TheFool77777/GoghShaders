using GoghShaders.Core;
using UnityEngine;

namespace GoghShaders.UI
{
    internal static class Panel
    {
        public static bool Visible;

        private static Rect _rect = new Rect(28f, 60f, 360f, 604f);
        private static bool _dragging;
        private static Vector2 _dragOff;
        private static bool _stylesReady;
        private static GUIStyle _bg, _head, _lbl, _sec, _btn, _btnOn, _val;
        private static Texture2D _tBg, _tHead, _tBtn, _tBtnOn;

        private static readonly string[] MoodShort = { "Auto", "Day", "Sunset", "Night", "RainD", "RainS", "RainN" };

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private static void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;
            _tBg = Solid(new Color(0.08f, 0.09f, 0.13f, 0.92f));
            _tHead = Solid(new Color(0.14f, 0.18f, 0.28f, 0.98f));
            _tBtn = Solid(new Color(0.18f, 0.21f, 0.28f, 0.95f));
            _tBtnOn = Solid(new Color(0.24f, 0.46f, 0.72f, 0.98f));

            _bg = new GUIStyle(GUI.skin.box);
            _bg.normal.background = _tBg;

            _head = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _head.normal.textColor = new Color(0.95f, 0.96f, 1.0f);
            _head.normal.background = _tHead;

            _sec = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _sec.normal.textColor = new Color(0.68f, 0.80f, 1.0f);

            _lbl = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            _lbl.normal.textColor = new Color(0.90f, 0.92f, 0.96f);

            _val = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleRight };
            _val.normal.textColor = new Color(0.80f, 0.88f, 1.0f);

            _btn = new GUIStyle(GUI.skin.button) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
            _btn.normal.background = _tBtn;
            _btn.hover.background = _tBtnOn;
            _btn.normal.textColor = new Color(0.90f, 0.92f, 0.96f);

            _btnOn = new GUIStyle(_btn);
            _btnOn.normal.background = _tBtnOn;
            _btnOn.normal.textColor = Color.white;
        }

        public static void OnGUI()
        {
            if (!Visible) return;
            EnsureStyles();

            _rect.x = Mathf.Clamp(_rect.x, 4f, Mathf.Max(4f, Screen.width - _rect.width - 4f));
            _rect.y = Mathf.Clamp(_rect.y, 4f, Mathf.Max(4f, Screen.height - _rect.height - 4f));

            var ev = Event.current;
            var headerRect = new Rect(_rect.x, _rect.y, _rect.width, 28f);
            if (ev.type == EventType.MouseDown && headerRect.Contains(ev.mousePosition))
            {
                _dragging = true;
                _dragOff = ev.mousePosition - new Vector2(_rect.x, _rect.y);
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp) _dragging = false;
            else if (_dragging && ev.type == EventType.MouseDrag)
            {
                _rect.x = ev.mousePosition.x - _dragOff.x;
                _rect.y = ev.mousePosition.y - _dragOff.y;
                ev.Use();
            }

            GUI.Box(_rect, string.Empty, _bg);
            GUI.Box(headerRect, $"  GoghShaders {ShadersMod.Version}   [{ShadersMod.ToggleKeyName} Toggle | {ShadersMod.PanelKeyName} Panel]", _head);

            float x = _rect.x + 12f;
            float w = _rect.width - 24f;
            float y = _rect.y + 34f;

            float qtr = (w - 18f) / 4f;
            if (GUI.Button(new Rect(x, y, qtr, 24f), ShadersMod.ModOn ? "ON" : "OFF", ShadersMod.ModOn ? _btnOn : _btn))
                ShadersMod.SetModOn(!ShadersMod.ModOn);
            if (GUI.Button(new Rect(x + (qtr + 6f), y, qtr, 24f), AgyCapture.Running ? "Capturing" : "Capture A/B", _btn))
                AgyCapture.StartAB();
            if (GUI.Button(new Rect(x + (qtr + 6f) * 2f, y, qtr, 24f), "Reload", _btn))
                AgyRenderManager.ReloadBundle();
            if (GUI.Button(new Rect(x + (qtr + 6f) * 3f, y, qtr, 24f), "Reset", _btn))
            {
                AgyTuning.Reset();
                AgyEnvController.RequestRefresh();
            }
            y += 30f;

            string roomMode = AgyRenderManager.HasSea ? "Outdoor (Sea)" : (AgyRenderManager.Outdoor ? "Outdoor" : "Indoor");
            string camName = AgyEnvController.MainCamera != null ? AgyEnvController.MainCamera.name : "NONE";
            GUI.Label(new Rect(x, y, w, 18f), $"Cam: {camName} | Atmo: {AgyRenderManager.AtmoFramesActive}f | {roomMode}", _lbl);
            y += 18f;
            GUI.Label(new Rect(x, y, w, 18f), $"Mood: {AgyPresets.Current.Name} | RealL: {AgyRenderManager.ActiveRealLightCount}/8 (R:{AgyRenderManager.ReusedLightTotal})", _lbl);
            y += 18f;
            GUI.Label(new Rect(x, y, w, 18f), $"Glow: {AgyRenderManager.ActiveShaderLightCount}/{AgyRenderManager.EmitterCount} (V:{AgyRenderManager.VolLightCount} S:{AgyRenderManager.SwitchLampCount} F:{AgyRenderManager.FlameLightCount} L:{AgyRenderManager.LocalLightCount} M:{AgyRenderManager.MatEmitCount})", _lbl);
            y += 18f;
            if (!string.IsNullOrEmpty(AgyCapture.LastStatus))
            {
                GUI.Label(new Rect(x, y, w, 16f), AgyCapture.LastStatus, _sec);
                y += 18f;
            }
            y += 4f;

            GUI.Label(new Rect(x, y, w, 18f), "MOOD PREVIEW (Auto = Follow Game)", _sec);
            y += 20f;
            float bw = (w - 18f) / 4f;
            for (int i = 0; i < MoodShort.Length; i++)
            {
                int col = i % 4, row = i / 4;
                int target = i - 1;
                bool sel = AgyTuning.ProfileOverride == target;
                if (GUI.Button(new Rect(x + col * (bw + 6f), y + row * 24f, bw, 21f), MoodShort[i], sel ? _btnOn : _btn))
                {
                    AgyTuning.ProfileOverride = target;
                    AgyEnvController.RequestRefresh();
                }
            }
            y += 52f;
            {
                // The mod's own weather (the same three choices as in the game's weather menu).
                string[] wl = { "天氣：遊戲", "下雪", "煙火" };
                float ww = (w - 12f) / 3f;
                for (int i = 0; i < 3; i++)
                    if (GUI.Button(new Rect(x + i * (ww + 6f), y, ww, 21f), wl[i], AgyWeather.Mode == i ? _btnOn : _btn)) AgyWeather.SetMode(i);
            }
            y += 26f;

            GUI.Label(new Rect(x, y, w, 18f), "FEATURES", _sec);
            y += 20f;
            float tw = (w - 12f) / 3f;
            float halfW = (w - 6f) * 0.5f;
            ToggleBtn(x, y, tw, "Sky", ref AgyTuning.UseSky);
            ToggleBtn(x + tw + 6f, y, tw, "3D Water", ref AgyTuning.UseWater);
            ToggleBtn(x + (tw + 6f) * 2f, y, tw, "Atmo/Rain", ref AgyTuning.UseAtmo);
            y += 24f;
            ToggleBtn(x, y, tw, "Lighting", ref AgyTuning.UseLights);
            ToggleBtn(x + tw + 6f, y, tw, "Real Light", ref AgyTuning.UseRealLights);
            ToggleBtn(x + (tw + 6f) * 2f, y, tw, "Lamp Glow", ref AgyTuning.UseBulbs);
            y += 24f;
            ToggleBtn(x, y, tw, "Post Grade", ref AgyTuning.UsePost);
            ToggleBtn(x + tw + 6f, y, tw, "GTAO", ref AgyTuning.UseAo);
            ToggleBtn(x + (tw + 6f) * 2f, y, tw, "4K Shadow", ref AgyTuning.UseShadows);
            y += 24f;
            ToggleBtn(x, y, halfW, "Hero Sun", ref AgyTuning.UseHeroSunAngle);
            ToggleBtn(x + halfW + 6f, y, halfW, "Force Out", ref AgyTuning.ForceOutdoor);
            y += 30f;

            GUI.Label(new Rect(x, y, w, 18f), "LIVE TUNING", _sec);
            y += 20f;
            SliderRow(x, ref y, w, "Exposure", ref AgyTuning.ExposureOffset, -0.8f, 0.8f);
            SliderRow(x, ref y, w, "Room Ambient", ref AgyTuning.RoomFillScale, 0.2f, 1.8f);
            SliderRow(x, ref y, w, "Light Style", ref AgyTuning.LightingBlend, 0f, 1f);
            SliderRow(x, ref y, w, "AO Strength", ref AgyTuning.AoScale, 0f, 1.8f);
            SliderRow(x, ref y, w, "Light Shafts", ref AgyTuning.ShaftScale, 0f, 2.0f);
            SliderRow(x, ref y, w, "Fog / Mist", ref AgyTuning.FogScale, 0f, 2.0f);
            SliderRow(x, ref y, w, "Rain & Wet", ref AgyTuning.RainScale, 0f, 1.8f);
            SliderRow(x, ref y, w, "Bulb Glow", ref AgyTuning.BulbScale, 0f, 2.0f);
            SliderRow(x, ref y, w, "Cloud Cover", ref AgyTuning.CloudCoverOffset, -0.4f, 0.4f);
            SliderRow(x, ref y, w, "Orig Sky Mix", ref AgyTuning.SkyOrigBlend, 0f, 1f);
            float stepsF = AgyTuning.CloudSteps;
            SliderRow(x, ref y, w, "Cloud Steps", ref stepsF, 24f, 72f, "0");
            AgyTuning.CloudSteps = Mathf.RoundToInt(stepsF);

            _rect.height = (y - _rect.y) + 12f;
        }

        private static void ToggleBtn(float x, float y, float w, string label, ref bool val)
        {
            if (GUI.Button(new Rect(x, y, w, 21f), val ? label + ": ON" : label + ": OFF", val ? _btnOn : _btn))
            {
                val = !val;
                AgyEnvController.RequestRefresh();
            }
        }

        private static void SliderRow(float x, ref float y, float w, string label, ref float val, float min, float max, string fmt = "0.00")
        {
            GUI.Label(new Rect(x, y, 96f, 18f), label, _lbl);
            val = GUI.HorizontalSlider(new Rect(x + 98f, y + 4f, w - 146f, 14f), val, min, max);
            GUI.Label(new Rect(x + w - 46f, y, 46f, 18f), val.ToString(fmt), _val);
            y += 22f;
        }
    }
}
