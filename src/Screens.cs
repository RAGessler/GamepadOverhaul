using System.Collections.Generic;
using System.Linq;
using NuclearOption.UI;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // Everything this mod draws, on a canvas of its own above the game's.
    internal static class Screens
    {
        private static GameObject root;
        private static TextMeshProUGUI filter, under, small;
        private static HintBar mapHints, menuHints, hangarHints;
        private static RectTransform cross, box, light;
        private static Dial dial;
        private static GameObject wheel;
        private static CanvasGroup wheelFade;
        // The game's own: its panels and wheel, a slice of the wheel at rest and pointed at, and an icon at rest and lit.
        internal static readonly Color Dark = new Color(0.047f, 0.082f, 0.122f, 0.75f);
        private static readonly Color sliceOff = new Color(0.047f, 0.082f, 0.122f, 0.5f), sliceOn = new Color(0.125f, 0.263f, 0.137f, 0.85f), white = new Color(0.92f, 0.92f, 0.92f);
        internal static readonly Color IconOff = new Color(0.62f, 0.62f, 0.62f), IconOn = new Color(0.5f, 1f, 0.5f);
        private static Canvas lightOrder;
        private static Image edge;
        private static TMP_FontAsset font;
        private static float scale;
        private static bool withHud;

        // A menu is up, so the pad is not ours.
        internal static bool Busy { get { return GameplayUI.GameIsPaused || LeaderboardMenu.IsOpen() || NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField; } }

        private static TMP_FontAsset Letters() { return Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault(f => f.name == "Brass Mono Regular"); }
        private static bool Build()
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            TextMeshProUGUI like = hud == null ? null : hud.GetComponentInChildren<TextMeshProUGUI>(true);
            // The letters of the game's menus. In the main menu there is no HUD to take any from.
            font = Letters() ?? (like != null ? like.font : TMP_Settings.defaultFontAsset);
            if (font == null) return false;
            withHud = like != null;
            scale = Plugin.TextSize.Value;
            root = new GameObject("GamepadOverhaulCanvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(root);
            Canvas c = root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 500;
            CanvasScaler s = root.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 1f;

            filter = Text(root.transform, 30f, new Vector2(0.5f, 0.76f));
            mapHints = new HintBar("Map hints", new Vector2(0.5f, 0f), new Vector2(0f, 12f), false);
            menuHints = new HintBar("Menu hints", new Vector2(1f, 0f), new Vector2(-12f, 10f), true);
            hangarHints = new HintBar("Aircraft hints", new Vector2(0f, 1f), new Vector2(20f, -172f), true); // below the game's messages

            cross = Holder("Crosshair");
            foreach (Vector2 way in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                Image i = Picture(cross, Color.white);
                i.rectTransform.sizeDelta = way.x == 0f ? new Vector2(2f, 16f) : new Vector2(16f, 2f);
                i.rectTransform.anchoredPosition = way * 24f;
            }
            box = Holder("Marked");
            Image frame = Picture(box, Color.white);
            frame.sprite = Frame(); frame.type = Image.Type.Sliced; frame.rectTransform.sizeDelta = new Vector2(34f, 34f);
            under = Text(box, 28f, new Vector2(0.5f, 0.5f));
            // On the left: the game writes a target's own figures on the right.
            under.alignment = TextAlignmentOptions.Right;
            under.rectTransform.pivot = new Vector2(1f, 0.5f);
            under.rectTransform.anchoredPosition = new Vector2(-36f, 0f); // clear of the arm of the crosshair
            light = Holder("Highlight");
            lightOrder = light.gameObject.AddComponent<Canvas>();
            edge = Picture(light, Color.white);
            edge.sprite = Focus(); edge.type = Image.Type.Sliced;
            edge.rectTransform.anchorMin = Vector2.zero; edge.rectTransform.anchorMax = Vector2.one; edge.rectTransform.sizeDelta = new Vector2(10f, 10f);

            BuildWheel();
            return true;
        }

        // The game's own wheel once more: the same ring, colours and icons, in the same place on the screen in flight.
        private const float Ring = 312f;
        private static int drawn;
        private static bool ofGame;                    // put together from the parts of the game's, which the main menu has not
        private static void BuildWheel()
        {
            RectTransform w = Holder("Wheel");
            wheel = w.gameObject;
            wheelFade = wheel.AddComponent<CanvasGroup>();
            wheelFade.alpha = 0f;                         // or it shows until it has faded out, though nobody opened it
            drawn = Filters.Changes; ofGame = SceneSingleton<RadialMenuMain>.i != null;
            dial = new Dial(w);
            small = Dial.Word(w, 17f, 124f);
            small.rectTransform.anchoredPosition = new Vector2(0f, -36f);
        }

        // The wheel itself, in flight, on the map and beside the slices in the settings.
        internal static Material Additive { get { return Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "additive_masked"); } }
        internal sealed class Dial
        {
            private readonly List<Image> slices = new List<Image>();
            private readonly List<Graphic> icons = new List<Graphic>();
            private readonly TextMeshProUGUI middle;
            private readonly Image disc0;

            internal Dial(Transform w)
            {
                RadialMenuMain game = SceneSingleton<RadialMenuMain>.i;
                Image[] parts = game == null ? new Image[0] : game.GetComponentsInChildren<Image>(true);
                Image disc = parts.FirstOrDefault(i => i.name == "background"), ring = parts.FirstOrDefault(i => i.name.StartsWith("sectorBackground"));
                GameObject action = game == null ? null : HarmonyLib.AccessTools.Field(typeof(RadialMenuMain), "actionPrefab").GetValue(game) as GameObject;
                Image like = action == null ? null : action.GetComponent<Image>();
                // The main menu has the pictures, but neither the ring nor the material.
                Material light = like != null ? like.material : Additive;
                Image under0 = disc0 = Picture(w, Dark);
                under0.sprite = disc != null ? disc.sprite : Round(false);
                under0.rectTransform.sizeDelta = Vector2.one * Ring;
                float each = 360f / Filters.Wheel.Count;
                for (int i = 0; i < Filters.Wheel.Count; i++)
                {
                    Image b = Picture(w, sliceOff);
                    b.sprite = ring != null ? ring.sprite : Round(true);
                    b.type = Image.Type.Filled; b.fillMethod = Image.FillMethod.Radial360; b.fillOrigin = (int)Image.Origin360.Top; b.fillClockwise = true;
                    b.fillAmount = (each - 1.2f) / 360f;                      // a hair's breadth between two
                    b.rectTransform.sizeDelta = Vector2.one * Ring;
                    b.rectTransform.localEulerAngles = new Vector3(0f, 0f, (0.5f - i) * each - 0.6f);
                    slices.Add(b);
                }
                for (int i = 0; i < Filters.Wheel.Count; i++)
                {
                    float a = i * each * Mathf.Deg2Rad;
                    Vector2 at = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Ring * 0.345f;
                    Sprite s = Filters.Icon(Filters.Wheel[i]);
                    if (s != null)
                    {
                        Image p = Picture(w, IconOff);
                        p.sprite = Wheels.Sharp(s); p.preserveAspect = true;
                        if (light != null) p.material = light;                // the pictures are white on black, and this leaves the black out
                        p.rectTransform.sizeDelta = Vector2.one * 54f; p.rectTransform.anchoredPosition = at;
                        icons.Add(p);
                    }
                    else
                    {
                        TextMeshProUGUI t = Word(w, 24f, 88f);
                        t.text = Logic.Lines(Filters.Wheel[i].Name); t.rectTransform.anchoredPosition = at;
                        icons.Add(t);
                    }
                }
                middle = Word(w, 24f, 124f);
            }
            // Long names get smaller instead of running into the next slice.
            internal static TextMeshProUGUI Word(Transform w, float size, float wide)
            {
                if (font == null) font = Letters() ?? TMP_Settings.defaultFontAsset; // the settings may come before anything else here
                TextMeshProUGUI t = Text(w, 1f, new Vector2(0.5f, 0.5f), false);
                t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = 9f;
                t.rectTransform.sizeDelta = new Vector2(wide, 60f);
                return t;
            }
            // Which one is pointed at and which is in force, -1 for none.
            internal void Paint(int on, int set, Color warn, string says = null)
            {
                disc0.color = Wheels.Disc(Dark);
                for (int i = 0; i < slices.Count; i++)
                {
                    slices[i].color = Wheels.Slice(i == on ? sliceOn : sliceOff, i == on);
                    icons[i].color = i == on ? IconOn : i == set ? warn : IconOff; // the one in force is the colour of the line that names it
                }
                if (says != null) Put(middle, says, white);
                else Put(middle, on < 0 ? "FILTER" : Logic.Lines(Filters.Wheel[on].Name), on < 0 ? IconOff : white);
            }
        }

        // Stand-ins for the game's ring and the disc behind it, with the same measures.
        private static readonly Sprite[] round = new Sprite[2];
        private static Sprite Round(bool ring)
        {
            int which = ring ? 1 : 0;
            if (round[which] != null) return round[which];
            const int n = 512;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color32[] all = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float far = new Vector2(x - (n - 1) / 2f, y - (n - 1) / 2f).magnitude, a = Mathf.Clamp01(240f - far);
                if (ring) a = Mathf.Min(a, Mathf.Clamp01(far - 109f));
                all[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            t.SetPixels32(all); t.Apply(); t.hideFlags = HideFlags.HideAndDontSave;
            return round[which] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // How big the wheel is, and how far from the middle it can go and still be on the screen.
        internal static float Radius { get { return Wheels.Of / 2f * Wheels.Size; } }
        internal static Vector2 Edge { get { return root == null ? Vector2.zero : ((RectTransform)root.transform).rect.size / 2f - new Vector2(Radius, Radius); } }

        internal static RectTransform Holder(string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(root.transform, false);
            return (RectTransform)g.transform;
        }
        internal static Image Picture(Transform parent, Color c)
        {
            GameObject g = new GameObject("Image", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            Image i = g.AddComponent<Image>();
            i.color = c; i.raycastTarget = false;
            return i;
        }
        internal static TextMeshProUGUI Text(Transform parent, float size, Vector2 at, bool edged = true)
        {
            GameObject g = new GameObject("Text", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size * scale; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            if (edged)
            {
            // Dark edge, readable over cloud and snow. The edge grows inwards too, so the letters are made that much fatter.
            Material m = t.fontMaterial;
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor("_OutlineColor", Color.black);
            m.SetFloat("_OutlineWidth", 0.18f);
            m.SetFloat("_FaceDilate", 0.22f);
            t.UpdateMeshPadding();
            }
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = at;
            t.rectTransform.sizeDelta = new Vector2(1200f, 40f);
            return t;
        }
        // A hollow square whose lines keep their width at any size.
        private static Sprite frameSprite;
        private static Sprite Frame()
        {
            if (frameSprite != null) return frameSprite;
            Texture2D t = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) t.SetPixel(x, y, x < 2 || y < 2 || x > 13 || y > 13 ? Color.white : Color.clear);
            t.Apply(); t.hideFlags = HideFlags.HideAndDontSave;
            return frameSprite = Sprite.Create(t, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
        }

        // The frame that shows where one is: a thin line with firm corners, like the game's boxes around targets, and a
        // soft shade outside it so that it can be seen on a white button and in front of snow.
        private static Sprite focusSprite;
        private static Sprite Focus()
        {
            if (focusSprite != null) return focusSprite;
            const int n = 96, shade = 12, arm = 26;                       // twice as fine as it is drawn
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
            {
                int dx = Mathf.Min(x, n - 1 - x) - shade, dy = Mathf.Min(y, n - 1 - y) - shade, d = Mathf.Min(dx, dy);
                Color c = Color.clear;
                if (d < 0) { float far = new Vector2(Mathf.Min(dx, 0), Mathf.Min(dy, 0)).magnitude / shade; c = new Color(0f, 0f, 0f, 0.5f * Mathf.Pow(Mathf.Clamp01(1f - far), 2f)); }
                else if (d < 5 && Mathf.Max(dx, dy) < arm) c = Color.white;
                else if (d >= 3 && d < 5) c = new Color(1f, 1f, 1f, 0.6f); // close to the button, the corners stand out from it
                else if (d < 3) c = new Color(0f, 0f, 0f, 0.35f);
                t.SetPixel(x, y, c);
            }
            t.Apply(); t.hideFlags = HideFlags.HideAndDontSave;
            return focusSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 200f, 0, SpriteMeshType.FullRect, Vector4.one * (shade + arm + 2));
        }
        private const float Shade = 6f;                                   // of it, as drawn

        // It glides from one thing to the next, quick enough never to be waited for.
        private static RectTransform litLast;
        private static Vector2 fromAt, fromSize, shownAt, shownSize;
        private static float glideFrom;
        private static void Frame(RectTransform t)
        {
            Rect part = Menus.Active ? Menus.Seen(t) : Panels.Whole(t);
            Vector2 a = Menus.OnScreen(t, part.min), z = Menus.OnScreen(t, part.max), at = Menus.OnScreen(t, part.center), size = new Vector2(Mathf.Abs(z.x - a.x), Mathf.Abs(z.y - a.y));
            float now = Time.unscaledTime;
            if (t != litLast)
            {
                bool shown = litLast != null || light.gameObject.activeSelf;
                fromAt = shown ? shownAt : at; fromSize = shown ? shownSize : size * 1.08f;
                glideFrom = now; litLast = t;
            }
            float left = 1f - Mathf.Clamp01((now - glideFrom) / 0.11f);
            left *= left * left;
            shownAt = Vector2.Lerp(at, fromAt, left); shownSize = Vector2.Lerp(size, fromSize, left);
            // A press is felt: the frame closes in for a moment.
            float press = Menus.Active ? 1f - Mathf.Clamp01((now - Menus.PressedAt) / 0.16f) : 0f;
            bool rows = Menus.Active && Menus.InList;                      // rows stand close together there
            light.position = shownAt;
            light.sizeDelta = shownSize / light.lossyScale.x;
            edge.rectTransform.sizeDelta = Vector2.one * 2f * (Shade + (rows ? 0f : 3f) - 3f * press);
            edge.color = Menus.Active && Menus.Sliding ? ThemeManager.Active.ColorTheme.Warning : Color.white;
        }

        private static void Put(TextMeshProUGUI t, string s, Color c)
        {
            bool on = !string.IsNullOrEmpty(s);
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            if (t.text != s) t.text = s;
            t.color = c;
        }

        internal static void Draw()
        {
            bool hud = SceneSingleton<CombatHUD>.i != null && SceneSingleton<DynamicMap>.i != null;
            if (root != null && (scale != Plugin.TextSize.Value || (hud && !withHud))) { Object.Destroy(root); root = null; }
            bool playing = Menus.Active || Placer.On || (hud && !Busy && (Units.Plane != null || MapPad.Active));
            if (!playing) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (root == null && !Build()) return;
            if (!root.activeSelf) root.SetActive(true);

            Color hostile = ThemeManager.Active.ColorTheme.MapIconHostile, calm = ThemeManager.Active.ColorTheme.AllClear, warn = ThemeManager.Active.ColorTheme.Warning;
            bool map = DynamicMap.mapMaximized;
            MapPad.State mode = MapPad.Mode;

            string f = hud && !Busy && map ? Filters.Current() : null; // only on the map: in flight the wheel shows it
            filter.rectTransform.anchorMin = filter.rectTransform.anchorMax = new Vector2(0.5f, 0.875f);
            Put(filter, f == null ? null : "FILTER: " + f, warn);

            bool hintsOn = Plugin.Hints.Value;
            List<Hint> menu = hintsOn && Menus.Active ? Menus.Hints() : null;
            // At the bottom right, but the list of the controls screen goes down to there, so at the top.
            RectTransform corner = menuHints.Place;
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1f, Controls.ScreenOpen ? 1f : 0f);
            corner.anchoredPosition = new Vector2(-12f, Controls.ScreenOpen ? -12f : 10f);
            menuHints.Show(Menus.Hangar ? null : menu, false, white);
            hangarHints.Show(Menus.Hangar ? menu : null, true, white);
            mapHints.Show(hintsOn && MapPad.Active && !Menus.Active ? OnMap(mode) : null, false, calm);

            // The game frames its own targets, with their figures. No second frame on top of that.
            bool target = MapPad.Under != null && SceneSingleton<CombatHUD>.i.IsTargetSelected(MapPad.Under.unit);
            cross.gameObject.SetActive(mode == MapPad.State.Map);
            if (mode == MapPad.State.Map) cross.position = MapPad.Centre;
            bool field = mode == MapPad.State.Map && MapPad.Field != null, marked = mode == MapPad.State.Map && MapPad.Under != null && !target;
            box.gameObject.SetActive(marked || field);
            if (field)
            {
                box.position = MapPad.Field.transform.position;
                Put(under, MapPad.Field.airbase.SavedAirbase.DisplayName, calm);
            }
            else if (marked)
            {
                Unit u = MapPad.Under.unit;
                box.position = MapPad.Under.transform.position;
                string player = Units.Player(u);
                Put(under, Units.Name(u) + "\n" + (string.IsNullOrEmpty(player) ? "" : player + "\n") + Units.Place(u), Units.Hostile(u) ? hostile : calm);
            }
            RectTransform framed = Placer.On ? null : Menus.Active ? Menus.Lit : mode == MapPad.State.Panels ? Panels.Lit : null;
            if (framed != null) Frame(framed); else litLast = null;
            light.gameObject.SetActive(framed != null);
            if (framed != null)
            {
                lightOrder.overrideSorting = true;
                lightOrder.sortingOrder = Mathf.Max(500, (Menus.Active ? Menus.ListLayer : 0) + 1); // in front of an open list
            }
            DrawWheel(map, calm, warn);
            Wheels.Draw(warn);
        }

        private static void DrawWheel(bool map, Color calm, Color warn)
        {
            if (drawn != Filters.Changes || (Placer.On && ofGame != (SceneSingleton<RadialMenuMain>.i != null))) { float seen = wheelFade.alpha; Object.Destroy(wheel); BuildWheel(); wheelFade.alpha = seen; }
            // Also while its place is being set, in the main menu too.
            bool placing = Placer.On, open = FilterWheel.Open || placing;
            if (placing) map = false;
            // It comes and goes as the game's does.
            wheelFade.alpha = Mathf.Clamp01(wheelFade.alpha + (open ? 10f : -8f) * Time.unscaledDeltaTime);
            if (!open && (map || wheelFade.alpha <= 0f)) { wheelFade.alpha = 0f; if (wheel.activeSelf) wheel.SetActive(false); return; }
            if (!wheel.activeSelf) wheel.SetActive(true);
            if (!open) return;
            RectTransform w = (RectTransform)wheel.transform;
            w.localScale = Vector3.one * Wheels.Size * Wheels.Of / Ring;  // as large as the game's two
            if (map) w.position = MapPad.Centre; else
            {
                Vector2 edge0 = Edge;
                w.anchoredPosition = new Vector2(Logic.Across(Plugin.WheelAcross.Value, edge0.x), Plugin.WheelUp.Value * edge0.y + (Plugin.WheelUp.Value == 0f ? 3f : 0f));
            }
            Filters.Current();
            dial.Paint(placing ? -1 : FilterWheel.Slice, placing ? -1 : Filters.Place, warn, placing ? Placer.Says : null);
            int n = placing ? 0 : FilterWheel.Drops;
            Put(small, n == 0 ? null : "drops " + n, warn);
        }

        private static List<Hint> OnMap(MapPad.State mode)
        {
            var h = new List<Hint>();
            Sprite cross = Pad.CrossPicture;
            if (mode == MapPad.State.Panels) { h.Add(new Hint("Move", cross, "D-PAD")); h.Add(new Hint("Press", Pad.Accept)); if (Filters.CanBeOnly(Panels.Lit)) h.Add(new Hint("Only this filter", Pad.Accept).Held()); else if (Filters.CanBeOnlyType(Panels.Lit)) h.Add(new Hint("Only this type", Pad.Accept).Held()); h.Add(new Hint("Back", Pad.Back)); return h; }
            if (mode == MapPad.State.Wheel) return h; // it works as the game's own wheels do, which explain nothing either
            bool orders = MapPad.Commands;
            MapIcon take = MapPad.Takes;
            if (!MapPad.Choosing || MapPad.Under != null) h.Add(new Hint("Target", Pad.Main));
            if (MapPad.Picks || (MapPad.Choosing && take == null && !orders)) h.Add(new Hint(MapPad.Chosen(MapPad.Field) ? "Choose aircraft" : "Select airfield", Pad.Accept));
            else if (take != null) h.Add(new Hint("Select unit", Pad.Second));
            else if (orders) h.Add(new Hint("Send here", Pad.Second));
            if (orders) h.Add(new Hint("Halt / release", Pad.Second).Held());
            if (!MapPad.Choosing) h.Add(new Hint("Drop", Pad.Cancel));
            h.Add(new Hint("Next", Pad.Before, Pad.Next));
            h.Add(new Hint("Zoom", Pad.ZoomIn, Pad.ZoomOut));
            if (!MapPad.Choosing && !orders) h.Add(new Hint("Filters", Pad.MapFilter).Held());
            if (!orders) h.Add(new Hint("Panels", Pad.Panels));
            return h;
        }
    }
}
