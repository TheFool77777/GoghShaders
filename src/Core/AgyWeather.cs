using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Il2CppCommon.Prefabs.CommonButton;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppProject.HomeScene.RoomScene;
using Il2CppProject.HomeScene.RoomScene.WeatherSelectGroupObject;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GoghShaders.Core
{
    /// <summary>
    /// The mod's own two kinds of weather, on top of the game's sunny and rainy: snow and a fireworks show.
    /// They are local to this player (the game knows nothing of them) and are picked in the game's own weather menu.
    /// </summary>
    public static class AgyWeather
    {
        public const int None = 0, SnowMode = 1, FireworksMode = 2;

        public static int Mode { get; private set; }
        public static float Snow { get; private set; }
        public static float Fireworks { get; private set; }

        private static readonly int IdWeather = Shader.PropertyToID("_AGY_Weather");
        private static bool _rainHeld;   // the game's rain was put away for the mod's weather

        /// <summary>The mod's two weather buttons, the mod's panel and the dev script.</summary>
        public static void SetMode(int m)
        {
            m = Mathf.Clamp(m, 0, 2);
            if (m == Mode) return;
            Mode = m;
            bool gameRainy = AgyEnvController.Raining;
            // Snow and the show are for a dry sky: the game itself is set to sunny (by its own button), and back to rain with them gone.
            if (m != None)
            {
                if (gameRainy && SetGameRain(false)) { _rainHeld = true; gameRainy = false; }
            }
            else if (_rainHeld)
            {
                _rainHeld = false;
                if (SetGameRain(true)) gameRainy = true;
            }
            AgyWeatherUi.Sync(gameRainy);
            MelonLogger.Msg("[GoghShaders] Weather -> " + (m == SnowMode ? "Snow" : m == FireworksMode ? "Fireworks" : "game's own"));
        }

        /// <summary>The player picked one of the game's own two kinds of weather in its menu: the mod's weather ends.</summary>
        public static void OnGamePick(bool rainy)
        {
            _rainHeld = false;
            if (Mode == None) return;
            Mode = None;
            AgyWeatherUi.Sync(rainy);
            MelonLogger.Msg("[GoghShaders] Weather -> game's own (" + (rainy ? "rainy" : "sunny") + ")");
        }

        private static bool SetGameRain(bool on)
        {
            if (AgyWeatherUi.PressGame(on)) return true;
            try { AgyEnvController.ForceGameRain(on); return true; } catch { return false; }
        }

        public static void Tick(float dt, bool modOn)
        {
            float ts = modOn && Mode == SnowMode ? 1f : 0f;
            float tf = modOn && Mode == FireworksMode ? 1f : 0f;
            Snow = Mathf.MoveTowards(Snow, ts, dt / 5f);
            Fireworks = Mathf.MoveTowards(Fireworks, tf, dt / 2.5f);

            // The show stands a little to the side of the moon, so that neither hides the other.
            var c = AgyEnvController.ActiveCelestialDir;
            float az = Mathf.Atan2(c.x, c.z) + 0.45f;
            float sea = AgyRenderManager.HasSea ? AgyRenderManager.SeaLevel : -1000f;
            Shader.SetGlobalVector(IdWeather, new Vector4(Snow, Fireworks, az, sea));

            try { AgyWeatherUi.Tick(modOn); } catch { }
        }

        /// <summary>A snow sky: more cloud, a veiled sun, fewer stars. The game's own light is left as it is.</summary>
        public static AgyMood Apply(AgyMood m)
        {
            float s = Snow;
            if (s <= 0.001f) return m;
            m.Overcast = Mathf.Lerp(m.Overcast, Mathf.Max(m.Overcast, 0.45f), s);
            m.CloudCover = Mathf.Lerp(m.CloudCover, Mathf.Max(m.CloudCover, Mathf.Min(m.CloudCover + 0.18f, 0.80f)), s);
            m.Stars *= Mathf.Lerp(1f, 0.45f, s);
            m.MilkyWay *= Mathf.Lerp(1f, 0.40f, s);
            return m;
        }
    }

    /// <summary>
    /// The game's weather menu is a row of buttons, sunny and rainy. With the mod it holds two more, snow and fireworks:
    /// copies of the game's own rainy button with their own icon, so they look and behave like the game's.
    /// Picking one of them leaves the game on sunny underneath; picking sunny or rainy hands the weather back to the game.
    /// With the mod switched off the two are put away and the row is the game's own again.
    /// </summary>
    public static class AgyWeatherUi
    {
        private sealed class Item
        {
            public GameObject Root;
            public Button Button;
            public CommonButtonBehaviour Common;
            public CanvasGroup Group;
            public GameObject Selected;
            public WeatherSelectGroupObjectView.WeatherItem Game;   // the game's own select logic for this button, where there is one

            public bool LooksSelected
            {
                get
                {
                    if (Selected != null) return Selected.activeSelf;
                    return Group != null && Group.alpha > _unselectedAlpha + 0.02f;
                }
            }

            public void SetSelected(bool on)
            {
                if (Game != null)
                {
                    try { Game.UpdateSelectFlag(on); return; } catch { Game = null; }
                }
                if (Selected != null && Selected.activeSelf != on) Selected.SetActive(on);
                if (Group != null) Group.alpha = on ? 1f : _unselectedAlpha;
            }
        }

        private sealed class RectEdit
        {
            public RectTransform Rect;
            public Vector2 Size0, Pos0, Size1, Pos1;
            public LayoutElement Element;
            public float Pref0, Pref1;
        }

        private static WeatherSelectGroupObjectView _view;
        private static Item _sunny, _rainy, _snow, _fireworks;
        private static readonly List<RectEdit> _edits = new List<RectEdit>();
        private static float _unselectedAlpha = 0.5f;
        private static float _nextScan, _nextFix;
        private static int _fails;
        private static bool _ownPress, _shown, _overriding;

        private static Texture2D _snowTex, _fwTex;
        private static Sprite _snowSprite, _fwSprite;

        private const string SnowName = "P_WeatherItem_AgySnow", FireworksName = "P_WeatherItem_AgyFireworks";

        public static void Tick(bool modOn)
        {
            float now = Time.unscaledTime;
            if (_view == null)
            {
                if (_sunny != null) Forget();
                if (now < _nextScan || _fails >= 4) return;
                _nextScan = now + 1.5f;
                try { TryHook(); }
                catch (Exception ex)
                {
                    Forget();
                    if (_fails++ == 0) MelonLogger.Warning("[GoghShaders] Weather menu: " + ex);
                }
                return;
            }

            if (modOn != _shown) Show(modOn);
            if (!_shown || AgyWeather.Mode == AgyWeather.None) return;

            // The game puts its own pick back whenever its weather changes or the menu opens: while the mod's weather is on, it is taken away again.
            if (now < _nextFix || !_view.gameObject.activeInHierarchy) return;
            bool fixedOne = false;
            if (_sunny.LooksSelected) { _sunny.SetSelected(false); fixedOne = true; }
            if (_rainy.LooksSelected) { _rainy.SetSelected(false); fixedOne = true; }
            var mine = AgyWeather.Mode == AgyWeather.SnowMode ? _snow : _fireworks;
            var other = mine == _snow ? _fireworks : _snow;
            if (!mine.LooksSelected) { mine.SetSelected(true); fixedOne = true; }
            if (other.LooksSelected) { other.SetSelected(false); fixedOne = true; }
            if (fixedOne) _nextFix = now + 0.2f;
        }

        /// <summary>Shows which weather is on: the mod's own button when the mod's weather is on, else the game's pick.</summary>
        public static void Sync(bool gameRainy)
        {
            if (_view == null || _sunny == null) return;
            _nextFix = 0f;
            int m = AgyWeather.Mode;
            if (_shown && m != AgyWeather.None)
            {
                _sunny.SetSelected(false);
                _rainy.SetSelected(false);
                _snow.SetSelected(m == AgyWeather.SnowMode);
                _fireworks.SetSelected(m == AgyWeather.FireworksMode);
                _overriding = true;
                return;
            }
            _snow.SetSelected(false);
            _fireworks.SetSelected(false);
            if (_overriding)
            {
                _overriding = false;
                _sunny.SetSelected(!gameRainy);
                _rainy.SetSelected(gameRainy);
            }
        }

        /// <summary>Presses the game's own sunny or rainy button for the player. False when there is no menu to press.</summary>
        public static bool PressGame(bool rainy)
        {
            var it = rainy ? _rainy : _sunny;
            if (_view == null || it == null || it.Button == null) return false;
            _ownPress = true;
            try { it.Button.onClick.Invoke(); }
            catch { return false; }
            finally { _ownPress = false; }
            return true;
        }

        /// <summary>Presses one of the four buttons as the player would: 0 sunny, 1 rainy, 2 snow, 3 fireworks (for the mod's own tests).</summary>
        public static string Click(int which)
        {
            if (_view == null || _sunny == null) return "no weather menu";
            var it = which == 0 ? _sunny : which == 1 ? _rainy : which == 2 ? _snow : _fireworks;
            if (it.Button == null) return "no button";
            it.Button.onClick.Invoke();
            return "clicked " + it.Root.name;
        }

        private static void Show(bool on)
        {
            _shown = on;
            try
            {
                if (_snow.Root.activeSelf != on) _snow.Root.SetActive(on);
                if (_fireworks.Root.activeSelf != on) _fireworks.Root.SetActive(on);
                for (int i = 0; i < _edits.Count; i++)
                {
                    var e = _edits[i];
                    if (e.Rect == null) continue;
                    if (e.Element != null) e.Element.preferredWidth = on ? e.Pref1 : e.Pref0;
                    else { e.Rect.sizeDelta = on ? e.Size1 : e.Size0; e.Rect.anchoredPosition = on ? e.Pos1 : e.Pos0; }
                }
                var root = _view.transform.TryCast<RectTransform>();
                if (root != null) LayoutRebuilder.MarkLayoutForRebuild(root);
            }
            catch (Exception ex) { MelonLogger.Warning("[GoghShaders] Weather menu layout: " + ex.Message); }
            Sync(AgyEnvController.Raining);
        }

        private static void Forget()
        {
            _view = null;
            _sunny = _rainy = _snow = _fireworks = null;
            _edits.Clear();
            _shown = false;
            _overriding = false;
        }

        // ---------------------------------------------------------------- hooking the menu

        private static void TryHook()
        {
            var arr = UnityEngine.Object.FindObjectsByType(Il2CppType.Of<WeatherSelectGroupObjectView>(), FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (arr == null || arr.Length == 0) return;
            WeatherSelectGroupObjectView v = null;
            for (int i = 0; i < arr.Length && v == null; i++) v = arr[i] != null ? arr[i].TryCast<WeatherSelectGroupObjectView>() : null;
            if (v == null) return;

            WeatherSelectGroupObjectView.WeatherItem gs = null, gr = null;
            try
            {
                var d = v._weatherItems;
                if (d != null)
                {
                    if (d.ContainsKey(WeatherType.Sunny)) gs = d[WeatherType.Sunny];
                    if (d.ContainsKey(WeatherType.Rainy)) gr = d[WeatherType.Rainy];
                }
            }
            catch { gs = gr = null; }
            try { _unselectedAlpha = WeatherSelectGroupObjectView.WeatherItem.UnselectedAlpha; } catch { }

            var sunny = gs != null ? FromGame(gs) : null;
            var rainy = gr != null ? FromGame(gr) : null;
            if (sunny == null || rainy == null)
            {
                sunny = FromName(v.transform, "P_WeatherItem_Sunny");
                rainy = FromName(v.transform, "P_WeatherItem_Rainy");
            }
            if (sunny == null || rainy == null || sunny.Button == null || rainy.Button == null) { _fails = 4; MelonLogger.Warning("[GoghShaders] Weather menu: its sunny / rainy buttons were not found."); return; }

            // Each button's own root: the topmost parent that does not also hold the other button.
            var sRoot = RootOf(sunny.Button.transform, rainy.Button.transform);
            var rRoot = RootOf(rainy.Button.transform, sunny.Button.transform);
            sunny.Root = sRoot.gameObject;
            rainy.Root = rRoot.gameObject;
            var row = rRoot.parent;
            if (row == null || sRoot.parent != row) { _fails = 4; MelonLogger.Warning("[GoghShaders] Weather menu: unexpected layout."); return; }

            // A copy from an earlier hook of the same menu is replaced.
            for (int i = row.childCount - 1; i >= 0; i--)
            {
                var ch = row.GetChild(i);
                if (ch.name == SnowName || ch.name == FireworksName) UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }

            var sr = sRoot.TryCast<RectTransform>();
            var rr = rRoot.TryCast<RectTransform>();
            float step = row.InverseTransformPoint(rr.position).x - row.InverseTransformPoint(sr.position).x;
            if (Mathf.Abs(step) < 1f) step = rr.rect.width + 4f;
            bool rowLaidOut = row.GetComponent<HorizontalOrVerticalLayoutGroup>() != null;

            MakeIcons(IconSize(rainy.Root));
            var snow = CloneOf(rainy, SnowName, _snowSprite);
            var fw = CloneOf(rainy, FireworksName, _fwSprite);
            int at = rRoot.GetSiblingIndex();
            snow.Root.transform.SetSiblingIndex(at + 1);
            fw.Root.transform.SetSiblingIndex(at + 2);
            if (!rowLaidOut)
            {
                var a = rr.anchoredPosition;
                snow.Root.transform.TryCast<RectTransform>().anchoredPosition = a + new Vector2(step, 0f);
                fw.Root.transform.TryCast<RectTransform>().anchoredPosition = a + new Vector2(step * 2f, 0f);
            }

            _edits.Clear();
            PlanWidening(v.transform, row.TryCast<RectTransform>(), Mathf.Abs(step) * 2f);

            sunny.Button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(OnSunny)));
            rainy.Button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(OnRainy)));
            snow.Button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(OnSnow)));
            fw.Button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(new Action(OnFireworks)));

            _view = v; _sunny = sunny; _rainy = rainy; _snow = snow; _fireworks = fw;
            _shown = true;
            _overriding = false;
            _fails = 0;
            Show(false);   // put away until the next tick, which shows them if the mod is on
            MelonLogger.Msg("[GoghShaders] Weather menu: sunny, rainy, snow, fireworks (row " + (rowLaidOut ? "laid out by the game" : "placed by the mod") + ", step " + step.ToString("F1") + ", " + _edits.Count + " widened).");
            WriteDumpIfDev();
        }

        private static Item FromGame(WeatherSelectGroupObjectView.WeatherItem g)
        {
            var cb = g._button;
            if (cb == null) return null;
            var b = cb._button != null ? cb._button : cb.GetComponentInChildren<Button>(true);
            return new Item { Button = b, Common = cb, Group = g._canvasGroup, Selected = g._onSelectActiveGameObject, Game = g };
        }

        private static Item FromName(Transform view, string name)
        {
            Transform t = FindDeep(view, name);
            if (t == null) return null;
            var cb = t.GetComponentInChildren<CommonButtonBehaviour>(true);
            var b = cb != null && cb._button != null ? cb._button : t.GetComponentInChildren<Button>(true);
            var circle = t.Find("CircleImage");
            return new Item { Button = b, Common = cb, Group = t.GetComponentInChildren<CanvasGroup>(true), Selected = circle != null ? circle.gameObject : null };
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        private static Transform RootOf(Transform t, Transform other)
        {
            var r = t;
            while (r.parent != null && !other.IsChildOf(r.parent)) r = r.parent;
            return r;
        }

        private static string PathFrom(Transform root, Transform t)
        {
            if (t == null) return null;
            if (t == root) return "";
            string p = t.name;
            for (var q = t.parent; q != null && q != root; q = q.parent) p = q.name + "/" + p;
            return p;
        }

        private static Transform At(Transform root, string path)
        {
            if (path == null) return null;
            return path.Length == 0 ? root : root.Find(path);
        }

        /// <summary>A copy of one of the game's buttons with its own icon, wired to the same select look.</summary>
        private static Item CloneOf(Item src, string name, Sprite icon)
        {
            var srcRoot = src.Root.transform;
            var go = UnityEngine.Object.Instantiate(src.Root, srcRoot.parent, false);
            go.name = name;
            var root = go.transform;

            var it = new Item { Root = go };
            var bt = At(root, PathFrom(srcRoot, src.Button != null ? src.Button.transform : null));
            it.Button = bt != null ? bt.GetComponent<Button>() : go.GetComponentInChildren<Button>(true);
            var ct = At(root, PathFrom(srcRoot, src.Common != null ? src.Common.transform : null));
            it.Common = ct != null ? ct.GetComponent<CommonButtonBehaviour>() : null;
            var gt = At(root, PathFrom(srcRoot, src.Group != null ? src.Group.transform : null));
            it.Group = gt != null ? gt.GetComponent<CanvasGroup>() : null;
            var st = At(root, PathFrom(srcRoot, src.Selected != null ? src.Selected.transform : null));
            it.Selected = st != null ? st.gameObject : null;

            // The game's own select look, pointed at the copy.
            try
            {
                var g = new WeatherSelectGroupObjectView.WeatherItem();
                g._button = it.Common;
                g._canvasGroup = it.Group;
                g._onSelectActiveGameObject = it.Selected;
                it.Game = g;
            }
            catch { it.Game = null; }

            // The copy's button sound: the game hands its buttons their sound player when it builds the room; the copy gets the same one.
            if (it.Common != null && src.Common != null)
            {
                try
                {
                    it.Common._soundEffectPlayer = src.Common._soundEffectPlayer;
                    it.Common._toastRequester = src.Common._toastRequester;
                    it.Common._shortcuts = src.Common._shortcuts;
                    it.Common._roomState = src.Common._roomState;
                    if (!it.Common._isInitialized) it.Common.InitBehaviour();
                }
                catch { }
            }

            var img = IconImage(root, it);
            if (img != null && icon != null)
            {
                img.sprite = icon;
                img.overrideSprite = null;
                img.preserveAspect = true;
            }
            return it;
        }

        /// <summary>The button's icon: the child called Image, else the image with a picture that is not the select ring or the button.</summary>
        private static Image IconImage(Transform root, Item it)
        {
            var t = root.Find("Image");
            var img = t != null ? t.GetComponent<Image>() : null;
            if (img != null) return img;
            var all = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; all != null && i < all.Length; i++)
            {
                var c = all[i];
                if (c == null || c.sprite == null) continue;
                if (it.Selected != null && c.transform.IsChildOf(it.Selected.transform)) continue;
                if (it.Button != null && c.transform.IsChildOf(it.Button.transform)) continue;
                return c;
            }
            return null;
        }

        private static int IconSize(GameObject itemRoot)
        {
            var img = IconImage(itemRoot.transform, new Item());
            float s = 64f;
            try { if (img != null && img.sprite != null) s = Mathf.Max(img.sprite.rect.width, img.sprite.rect.height); } catch { }
            return Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(s * 2f)), 64, 256);
        }

        /// <summary>
        /// The row grows by the two new buttons. Its frame (and the outline drawn around it) is widened by as much, its left edge kept
        /// where it is. Whatever the game's own layout already sizes is left to it.
        /// </summary>
        private static void PlanWidening(Transform view, RectTransform row, float extra)
        {
            if (row == null || extra <= 0f) return;
            var chain = new List<RectTransform>();
            for (var t = row; t != null && t != view; t = t.parent != null ? t.parent.TryCast<RectTransform>() : null) chain.Add(t);
            // outermost first, so that each one knows how much its parent grew
            var grew = new Dictionary<IntPtr, float>();
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                var r = chain[i];
                float parentGrew = r.parent != null && grew.TryGetValue(r.parent.Pointer, out var pg) ? pg : 0f;
                float w0 = r.rect.width;
                grew[r.Pointer] = Plan(r, extra, parentGrew) ? extra : (Stretched(r) ? parentGrew : 0f);
                // the frame's other children that span it (its outline) grow with it
                if (i > 0 && grew[r.Pointer] > 0f)
                {
                    for (int k = 0; k < r.childCount; k++)
                    {
                        var s = r.GetChild(k).TryCast<RectTransform>();
                        if (s == null || s.Pointer == chain[i - 1].Pointer || Stretched(s)) continue;
                        if (s.rect.width < w0 * 0.7f) continue;
                        Plan(s, extra, grew[r.Pointer]);
                    }
                }
            }
        }

        private static bool Stretched(RectTransform r) => Mathf.Abs(r.anchorMax.x - r.anchorMin.x) > 0.0001f;

        private static bool Plan(RectTransform r, float extra, float parentGrew)
        {
            var parent = r.parent;
            var lg = parent != null ? parent.GetComponent<HorizontalOrVerticalLayoutGroup>() : null;
            if (lg != null && lg.childControlWidth)
            {
                var le = r.GetComponent<LayoutElement>();
                if (le == null) le = r.gameObject.AddComponent<LayoutElement>();
                float p0 = le.preferredWidth;
                float baseW = p0 > 0f ? p0 : r.rect.width;
                _edits.Add(new RectEdit { Rect = r, Element = le, Pref0 = p0, Pref1 = baseW + extra });
                return true;
            }
            if (lg != null || Stretched(r)) return false;   // placed or sized by the game's layout / follows its parent
            var fit = r.GetComponent<ContentSizeFitter>();
            if (fit != null && fit.horizontalFit != ContentSizeFitter.FitMode.Unconstrained) return false;
            var size0 = r.sizeDelta;
            var pos0 = r.anchoredPosition;
            // left edge = anchor point + position - pivot * width; the anchor point moves with the parent's growth
            var pos1 = pos0 + new Vector2(r.pivot.x * extra - r.anchorMin.x * parentGrew, 0f);
            _edits.Add(new RectEdit { Rect = r, Size0 = size0, Pos0 = pos0, Size1 = size0 + new Vector2(extra, 0f), Pos1 = pos1 });
            return true;
        }

        private static void OnSunny() { if (!_ownPress) AgyWeather.OnGamePick(false); }
        private static void OnRainy() { if (!_ownPress) AgyWeather.OnGamePick(true); }
        private static void OnSnow() { AgyWeather.SetMode(AgyWeather.SnowMode); }
        private static void OnFireworks() { AgyWeather.SetMode(AgyWeather.FireworksMode); }

        // ---------------------------------------------------------------- icons

        /// <summary>White line icons in the game's style (thin round strokes), drawn once: a snowflake and a burst of fireworks.</summary>
        private static void MakeIcons(int size)
        {
            if (_snowSprite == null || _snowTex == null || _snowTex.width != size)
            {
                _snowTex = Draw(size, "AGY_IconSnow", Snowflake);
                _snowSprite = ToSprite(_snowTex);
            }
            if (_fwSprite == null || _fwTex == null || _fwTex.width != size)
            {
                _fwTex = Draw(size, "AGY_IconFireworks", Burst);
                _fwSprite = ToSprite(_fwTex);
            }
        }

        private struct Seg { public Vector2 A, B; public float R; }

        // Shapes in [-1, 1], y up. R is the stroke's half width (a dot is a segment of length 0).
        private const float Stroke = 0.062f;

        private static List<Seg> Snowflake()
        {
            var l = new List<Seg>();
            const float arm = 0.84f, at = 0.52f, branch = 0.25f;
            for (int k = 0; k < 6; k++)
            {
                float a = Mathf.PI * 0.5f + k * Mathf.PI / 3f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                l.Add(new Seg { A = d * 0.0f, B = d * arm, R = Stroke });
                var p = d * at;
                for (int s = -1; s <= 1; s += 2)
                {
                    float b = a + s * 0.80f;
                    l.Add(new Seg { A = p, B = p + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * branch, R = Stroke });
                }
            }
            return l;
        }

        private static List<Seg> Burst()
        {
            var l = new List<Seg>();
            for (int k = 0; k < 8; k++)
            {
                float a = Mathf.PI * 0.5f + k * Mathf.PI / 4f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                bool longRay = (k & 1) == 0;
                l.Add(new Seg { A = d * 0.30f, B = d * (longRay ? 0.86f : 0.62f), R = Stroke });
                if (!longRay) l.Add(new Seg { A = d * 0.84f, B = d * 0.84f, R = Stroke * 1.05f });
            }
            l.Add(new Seg { A = Vector2.zero, B = Vector2.zero, R = Stroke * 1.1f });
            return l;
        }

        private static Texture2D Draw(int n, string name, Func<List<Seg>> shape)
        {
            var segs = shape();
            var px = new Il2CppStructArray<Color32>(n * n);
            float toUnit = 2f / n;                // one pixel in shape units
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) * toUnit - 1f, (y + 0.5f) * toUnit - 1f);
                    float cover = 0f;
                    for (int i = 0; i < segs.Count; i++)
                    {
                        var s = segs[i];
                        float d = DistToSeg(p, s.A, s.B) - s.R;          // < 0 inside the stroke
                        float c = Mathf.Clamp01(0.5f - d / toUnit);     // about one pixel of soft edge
                        if (c > cover) cover = c;
                        if (cover >= 1f) break;
                    }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
                }
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Sprite ToSprite(Texture2D tex)
        {
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = tex.name;
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            return (p - (a + ab * t)).magnitude;
        }

        // ---------------------------------------------------------------- dev

        /// <summary>The menu as it stands (for the mod's own checks): every object with its rect and components.</summary>
        public static string Dump()
        {
            if (_view == null) return "no weather menu";
            var sb = new StringBuilder();
            sb.AppendLine("mode " + AgyWeather.Mode + " shown " + _shown + " overriding " + _overriding + " unselectedAlpha " + _unselectedAlpha);
            DumpRec(_view.transform, 0, sb);
            for (int i = 0; i < _edits.Count; i++)
            {
                var e = _edits[i];
                sb.AppendLine("edit " + (e.Rect != null ? e.Rect.name : "?") + (e.Element != null ? $" pref {e.Pref0:F1}->{e.Pref1:F1}" : $" size {e.Size0}->{e.Size1} pos {e.Pos0}->{e.Pos1}"));
            }
            return sb.ToString();
        }

        private static void DumpRec(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(' ', depth * 2).Append(t.name);
            if (!t.gameObject.activeSelf) sb.Append(" (off)");
            var rt = t.TryCast<RectTransform>();
            if (rt != null)
                sb.Append($"  anchors {rt.anchorMin}-{rt.anchorMax} pivot {rt.pivot} pos {rt.anchoredPosition} sizeDelta {rt.sizeDelta} rect {rt.rect.width:F1}x{rt.rect.height:F1}");
            var comps = t.GetComponents(Il2CppType.Of<Component>());
            for (int i = 0; comps != null && i < comps.Length; i++)
            {
                var c = comps[i];
                if (c == null) continue;
                string n = c.GetIl2CppType().Name;
                if (n == "RectTransform" || n == "Transform") continue;
                sb.Append(" [").Append(n);
                var cg = c.TryCast<CanvasGroup>();
                if (cg != null) sb.Append(" a=").Append(cg.alpha.ToString("F2"));
                sb.Append(']');
            }
            sb.AppendLine();
            for (int i = 0; i < t.childCount; i++) DumpRec(t.GetChild(i), depth + 1, sb);
        }

        private static void WriteDumpIfDev()
        {
            try
            {
                string dir = Path.Combine(MelonEnvironment.UserDataDirectory, "GoghShaders", "auto");
                if (!Directory.Exists(dir)) return;
                Directory.CreateDirectory(Path.Combine(dir, "out"));
                File.WriteAllText(Path.Combine(dir, "out", "weather_menu.txt"), Dump());
            }
            catch { }
        }
    }
}
