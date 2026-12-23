using System;
using System.IO;
using System.Runtime.InteropServices;
using GoghShaders.UI;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

[assembly: MelonInfo(typeof(GoghShaders.Core.ShadersMod), "GoghShaders", "1.0.0", "yakou")]
[assembly: MelonGame("gogh Japan", "gogh")]
[assembly: MelonColor(255, 130, 210, 255)]

namespace GoghShaders.Core
{
    public sealed class ShadersMod : MelonMod
    {
        public const string Version = "1.0.0";

        public static bool ModOn { get; private set; } = true;
        public static string ToggleKeyName { get; private set; } = "F6";
        public static string PanelKeyName { get; private set; } = "F5";

        private static MelonPreferences_Category _cat;
        private static MelonPreferences_Entry<bool> _enabled;
        private static MelonPreferences_Entry<string> _toggleKey, _panelKey, _activePack;

        private string _bundlePath;
        private int _toggleVk, _panelVk;
        private bool _toggleDown, _panelDown;
        private bool _loadKicked;
        private bool _errLogged;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        public override void OnInitializeMelon()
        {
            AgyAutoView.Init(HarmonyInstance);
            _cat = MelonPreferences.CreateCategory("GoghShaders");
            _enabled = _cat.CreateEntry("Enabled", true, description: "Master switch. The toggle key flips this while playing.");
            _toggleKey = _cat.CreateEntry("ToggleKey", "F6", description: "Turns the whole look on / off (F1-F12, Insert, Home, End, PageUp, PageDown, Pause).");
            _panelKey = _cat.CreateEntry("PanelKey", "F5", description: "Opens the live tuning panel.");
            _activePack = _cat.CreateEntry("ActivePack", "Default", description: "Folder name under UserData/GoghShaders/packs.");

            ModOn = _enabled.Value;
            ToggleKeyName = string.IsNullOrWhiteSpace(_toggleKey.Value) ? "F6" : _toggleKey.Value.Trim();
            PanelKeyName = string.IsNullOrWhiteSpace(_panelKey.Value) ? "F5" : _panelKey.Value.Trim();
            _toggleVk = KeyNameToVk(ToggleKeyName, 0x75); // F6
            _panelVk = KeyNameToVk(PanelKeyName, 0x74);   // F5

            // The effects are read straight out of this DLL: nothing is installed or written next to the game
            _bundlePath = EmbeddedResource.DllPath();

            LoggerInstance.Msg($"GoghShaders {Version} ready. {ToggleKeyName} = ON/OFF, {PanelKeyName} = Live Panel.");
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            AgyAutoView.LastScene = sceneName ?? "";
            AgyEnvController.OnSceneLoaded();
            AgyRenderManager.OnSceneLoaded();
        }

        public override void OnUpdate()
        {
            if (!_loadKicked)
            {
                _loadKicked = true;
                AgyRenderManager.BeginLoad(_bundlePath);
            }

            bool focused = Application.isFocused;
            bool t = focused && (GetAsyncKeyState(_toggleVk) & 0x8000) != 0;
            bool p = focused && (GetAsyncKeyState(_panelVk) & 0x8000) != 0;
            if (t && !_toggleDown) SetModOn(!ModOn);
            if (p && !_panelDown) Panel.Visible = !Panel.Visible;
            _toggleDown = t;
            _panelDown = p;
        }

        public override void OnLateUpdate()
        {
            try
            {
                float now = Time.unscaledTime;
                float dt = Time.unscaledDeltaTime;
                AgyAuto.Tick(now);
                AgyCapture.Tick();
                AgyEnvController.Update(now, dt, ModOn);
                AgyWeather.Tick(dt, ModOn);
                AgyLookToggle.Tick(ModOn);
                AgyRenderManager.Update(now, dt);
            }
            catch (Exception ex)
            {
                if (!_errLogged)
                {
                    _errLogged = true;
                    LoggerInstance.Warning($"[GoghShaders] Update error: {ex}");
                }
            }
        }

        public override void OnGUI()
        {
            try { Panel.OnGUI(); } catch { }
        }

        public override void OnApplicationQuit()
        {
            try { AgyEnvController.RestoreAll(); } catch { }
        }

        public static void SetModOn(bool on)
        {
            if (ModOn == on) return;
            ModOn = on;
            try { _enabled.Value = on; } catch { }
            MelonLogger.Msg(on ? "[GoghShaders] ON" : "[GoghShaders] OFF (game look restored)");
        }

        private static int KeyNameToVk(string name, int fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            name = name.Trim().ToUpperInvariant();
            if (name.Length >= 2 && name[0] == 'F' && int.TryParse(name.Substring(1), out int n) && n >= 1 && n <= 12)
                return 0x70 + (n - 1);
            switch (name)
            {
                case "INSERT": return 0x2D;
                case "HOME": return 0x24;
                case "END": return 0x23;
                case "PAGEUP": return 0x21;
                case "PAGEDOWN": return 0x22;
                case "PAUSE": return 0x13;
                case "SCROLLLOCK": return 0x91;
            }
            return fallback;
        }
    }
}
