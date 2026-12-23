using System;
using Il2CppCommon.Prefabs.CommonSwitchButton;
using Il2CppInterop.Runtime;
using Il2CppProject.HomeScene.RoomScene.SwitchVolumetricLightButtonObject;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GoghShaders.Core
{
    /// <summary>
    /// The room menu has a 上帝光 (god rays) switch row. The mod adds a matching 光影 row right under it, a copy of that row,
    /// and it is the same switch as the F6 key, both ways.
    /// </summary>
    public static class AgyLookToggle
    {
        private const string RowName = "GoghShaders_LookSwitchRow";
        private const string Label = "光影";

        private static SwitchVolumetricLightButtonObjectView _view;
        private static GameObject _row;
        private static CommonSwitchButtonBehaviour _switch;
        private static TMP_Text _label;
        private static RectTransform _hitRect;
        private static bool _shownOn;
        private static float _nextScan;
        private static int _fails;
        private static int _clickedFrame = -1;
        private static bool _pressedOnSwitch;
        private static bool _loggedClick;

        public static void Tick(bool modOn)
        {
            if (_view == null || _row == null)
            {
                _view = null;
                _row = null;
                _switch = null;
                _label = null;
                _hitRect = null;
                // Only once the room is up and the effects are loaded: nothing is touched while the game starts
                if (!AgyRenderManager.BundleReady || AgyEnvController.MainCamera == null) return;
                float now = Time.unscaledTime;
                if (now < _nextScan || _fails >= 4) return;
                _nextScan = now + 1.5f;
                try { TryHook(modOn); }
                catch (Exception ex)
                {
                    _row = null;
                    if (_fails++ == 0) MelonLogger.Warning("[GoghShaders] Look switch: " + ex);
                }
                return;
            }

            // A click on the switch that the game's button did not deliver (EventSystem runs before LateUpdate, so a
            // delivered click has already set _clickedFrame this frame)
            try
            {
                var mouse = Mouse.current;
                if (mouse != null && _row.activeInHierarchy)
                {
                    Vector2 p = mouse.position.ReadValue();
                    if (mouse.leftButton.wasPressedThisFrame) _pressedOnSwitch = OverSwitch(p);
                    if (mouse.leftButton.wasReleasedThisFrame)
                    {
                        if (_pressedOnSwitch && OverSwitch(p) && _clickedFrame != Time.frameCount) Toggle("pointer");
                        _pressedOnSwitch = false;
                    }
                }
            }
            catch { }

            // F6 (or the panel) changed it: the switch follows
            if (_switch != null && modOn != _shownOn)
            {
                _shownOn = modOn;
                try { _switch.UpdateIsOn(modOn); } catch { }
            }

            // The game's localizer may write the copied 上帝光 label back
            if (_label != null && _label.text != Label) _label.text = Label;
        }

        private static void OnClicked()
        {
            Toggle("button");
        }

        private static void Toggle(string how)
        {
            if (_clickedFrame == Time.frameCount) return;
            _clickedFrame = Time.frameCount;
            if (!_loggedClick)
            {
                _loggedClick = true;
                MelonLogger.Msg("[GoghShaders] Look switch clicked (" + how + ").");
            }
            ShadersMod.SetModOn(!ShadersMod.ModOn);
            bool on = ShadersMod.ModOn;
            _shownOn = on;
            try { _switch?.UpdateIsOn(on); } catch { }
        }

        private static bool OverSwitch(Vector2 screen)
        {
            if (_hitRect == null) return false;
            var canvas = _hitRect.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null)
            {
                var root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
                if (root.renderMode != RenderMode.ScreenSpaceOverlay) cam = root.worldCamera;
            }
            return RectTransformUtility.RectangleContainsScreenPoint(_hitRect, screen, cam);
        }

        // The copied row may carry a "not interactable" state from the original: open everything up
        private static void MakeInteractable(GameObject row, CommonSwitchButtonBehaviour sw)
        {
            var groups = row.GetComponentsInChildren<CanvasGroup>(true);
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] == null) continue;
                groups[i].interactable = true;
                groups[i].blocksRaycasts = true;
            }
            var sels = row.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < sels.Length; i++)
                if (sels[i] != null) sels[i].interactable = true;
            try { if (sw._switchButton != null) sw._switchButton.SetInteractable(true); } catch { }
            try { sw.SetInteractable(true); } catch { }
        }

        private static void TryHook(bool modOn)
        {
            var arr = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<SwitchVolumetricLightButtonObjectView>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (arr == null || arr.Length == 0) return;
            SwitchVolumetricLightButtonObjectView v = null;
            for (int i = 0; i < arr.Length && v == null; i++) v = arr[i] != null ? arr[i].TryCast<SwitchVolumetricLightButtonObjectView>() : null;
            if (v == null) return;

            var srcSwitch = v._lightingSwitchButton;
            if (srcSwitch == null) { _fails = 4; MelonLogger.Warning("[GoghShaders] Look switch: the 上帝光 switch was not found."); return; }
            MelonLogger.Msg("[GoghShaders] Look switch: 上帝光 row found, adding 光影 row...");

            // The row = the smallest parent of the view that also holds its label
            Transform src = v.transform;
            while (src.GetComponentInChildren<TMP_Text>(true) == null && src.parent != null) src = src.parent;
            var parent = src.parent;
            if (parent == null) { _fails = 4; return; }

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var ch = parent.GetChild(i);
                if (ch.name == RowName) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }

            // Copy under an inactive holder, so nothing on the copy runs before the game's view and Zenject parts are removed
            var holder = new GameObject("GoghShaders_CloneHolder");
            holder.SetActive(false);
            GameObject row;
            try
            {
                row = UnityEngine.Object.Instantiate(src.gameObject, holder.transform, false);
                row.name = RowName;
                var views = row.GetComponentsInChildren<SwitchVolumetricLightButtonObjectView>(true);
                for (int i = 0; i < views.Length; i++)
                    if (views[i] != null) UnityEngine.Object.DestroyImmediate(views[i]);
                var comps = row.GetComponentsInChildren<Component>(true);
                for (int i = comps.Length - 1; i >= 0; i--)
                    if (comps[i] != null && IsZenject(comps[i])) UnityEngine.Object.DestroyImmediate(comps[i]);
                row.transform.SetParent(parent, false);
                row.transform.SetSiblingIndex(src.GetSiblingIndex() + 1);
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }

            if (parent.GetComponent<LayoutGroup>() == null)
            {
                var sr = src.TryCast<RectTransform>();
                var rr = row.transform.TryCast<RectTransform>();
                if (sr != null && rr != null) rr.anchoredPosition = sr.anchoredPosition - new Vector2(0f, sr.rect.height + 8f);
            }

            var sw = row.GetComponentInChildren<CommonSwitchButtonBehaviour>(true);
            if (sw == null) { UnityEngine.Object.Destroy(row); _fails = 4; MelonLogger.Warning("[GoghShaders] Look switch: copy has no switch."); return; }

            // Button sound etc., as for the weather buttons
            var cb = sw._switchButton;
            var srcCb = srcSwitch._switchButton;
            if (cb != null && srcCb != null)
            {
                try
                {
                    cb._soundEffectPlayer = srcCb._soundEffectPlayer;
                    cb._toastRequester = srcCb._toastRequester;
                    cb._shortcuts = srcCb._shortcuts;
                    cb._roomState = srcCb._roomState;
                    if (!cb._isInitialized) cb.InitBehaviour();
                }
                catch { }
            }

            Button btn = cb != null && cb._button != null ? cb._button : sw.GetComponentInChildren<Button>(true);
            if (btn == null) { UnityEngine.Object.Destroy(row); _fails = 4; MelonLogger.Warning("[GoghShaders] Look switch: copy has no button."); return; }
            btn.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(OnClicked)));

            TMP_Text label = null;
            var texts = row.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; texts != null && i < texts.Length && label == null; i++)
            {
                var t = texts[i];
                if (t != null && !t.transform.IsChildOf(sw.transform)) label = t;
            }
            if (label != null) label.text = Label;

            try { sw.InitBehaviour(modOn); } catch { }
            try { sw.UpdateIsOn(modOn); } catch { }
            row.SetActive(true);
            MakeInteractable(row, sw);

            _view = v;
            _row = row;
            _switch = sw;
            _label = label;
            _hitRect = btn.transform.TryCast<RectTransform>() ?? sw.transform.TryCast<RectTransform>();
            _shownOn = modOn;
            _fails = 0;

            var root = parent.TryCast<RectTransform>();
            if (root != null) LayoutRebuilder.MarkLayoutForRebuild(root);
            MelonLogger.Msg("[GoghShaders] Look switch added under 上帝光.");
        }

        private static bool IsZenject(Component c)
        {
            try
            {
                for (var t = c.GetIl2CppType(); t != null; t = t.BaseType)
                {
                    string ns = t.Namespace;
                    if (ns != null && ns.IndexOf("Zenject", StringComparison.Ordinal) >= 0) return true;
                }
            }
            catch { }
            return false;
        }
    }
}
