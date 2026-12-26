using System.Collections.Generic;
using NuclearOption.UI;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CouchPilot
{
    // Everything this mod draws, on a canvas of its own above the game's.
    internal static class Screens
    {
        private static GameObject root;
        private static TextMeshProUGUI filter, under, hints, middle, side;
        private static RectTransform cross, box, aim, light;
        private static readonly List<Image> slices = new List<Image>();
        private static readonly List<TextMeshProUGUI> words = new List<TextMeshProUGUI>();
        private static GameObject wheel, middleBack;
        private static Canvas lightOrder;
        private static Image edge;
        private static TMP_FontAsset font;
        private static float scale;
        private static bool withHud;

        // A menu is up, so the pad is not ours.
        internal static bool Busy { get { return GameplayUI.GameIsPaused || LeaderboardMenu.IsOpen() || NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField; } }

        private static bool Build()
        {
            // In the main menu there is no HUD to take the letters from. Nothing is written there, only framed.
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            TextMeshProUGUI like = hud == null ? null : hud.GetComponentInChildren<TextMeshProUGUI>(true);
            font = like != null ? like.font : TMP_Settings.defaultFontAsset;
            if (font == null) return false;
            withHud = like != null;
            scale = Plugin.TextSize.Value;
            root = new GameObject("CouchPilotCanvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(root);
            Canvas c = root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 500;
            CanvasScaler s = root.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 1f;

            filter = Text(root.transform, 30f, new Vector2(0.5f, 0.76f));
            hints = Text(root.transform, 28f, new Vector2(0.5f, 0.025f));

            side = Text(root.transform, 28f, new Vector2(0f, 1f));
            side.alignment = TextAlignmentOptions.TopLeft; side.rectTransform.pivot = new Vector2(0f, 1f); side.rectTransform.anchoredPosition = new Vector2(24f, -24f);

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
            under.rectTransform.anchoredPosition = new Vector2(-26f, 0f);
            aim = Holder("Looked at");
            frame = Picture(aim, new Color(1f, 1f, 1f, 0.85f));
            frame.sprite = Frame(); frame.type = Image.Type.Sliced; frame.rectTransform.sizeDelta = new Vector2(38f, 38f);
            Canvas.preWillRenderCanvases -= Aim;
            Canvas.preWillRenderCanvases += Aim;
            light = Holder("Highlight");
            lightOrder = light.gameObject.AddComponent<Canvas>();
            edge = Picture(light, Color.white);
            edge.sprite = Frame(); edge.type = Image.Type.Sliced;
            edge.rectTransform.anchorMin = Vector2.zero; edge.rectTransform.anchorMax = Vector2.one; edge.rectTransform.sizeDelta = new Vector2(10f, 10f);

            RectTransform w = Holder("Wheel");
            wheel = w.gameObject;
            slices.Clear(); words.Clear();
            for (int i = 0; i < Filters.Names.Length; i++)
            {
                float a = i * Mathf.PI * 2f / Filters.Names.Length;
                Image b = Picture(w, new Color(0f, 0f, 0f, 0.8f));
                b.rectTransform.sizeDelta = new Vector2(210f, 54f) * Mathf.Lerp(1f, scale, 0.6f);
                b.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(a) * 285f, Mathf.Cos(a) * 205f) * Mathf.Lerp(1f, scale, 0.6f);
                slices.Add(b);
                TextMeshProUGUI t = Text(b.transform, 28f, new Vector2(0.5f, 0.5f));
                t.text = Filters.Names[i];
                words.Add(t);
            }
            Image back = Picture(w, new Color(0f, 0f, 0f, 0.85f));
            back.rectTransform.sizeDelta = new Vector2(290f, 54f) * Mathf.Lerp(1f, scale, 0.6f);
            middleBack = back.gameObject;
            middle = Text(w, 28f, new Vector2(0.5f, 0.5f));
            return true;
        }

        private static string Flight() { int f = Menus.Flight; return f == 1 ? "\n" + Pad.Label(Pad.Y) + " FLY NOW" : f == 2 ? "\n" + Pad.Label(Pad.Y) + " to get this aircraft" : ""; }
        private static RectTransform Holder(string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(root.transform, false);
            return (RectTransform)g.transform;
        }
        private static Image Picture(Transform parent, Color c)
        {
            GameObject g = new GameObject("Image", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            Image i = g.AddComponent<Image>();
            i.color = c; i.raycastTarget = false;
            return i;
        }
        private static TextMeshProUGUI Text(Transform parent, float size, Vector2 at)
        {
            GameObject g = new GameObject("Text", typeof(RectTransform));
            g.transform.SetParent(parent, false);
            TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size * scale; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
            // Dark edge, readable over cloud and snow. The edge grows inwards too, so the letters are made that much fatter.
            Material m = t.fontMaterial;
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor("_OutlineColor", Color.black);
            m.SetFloat("_OutlineWidth", 0.18f);
            m.SetFloat("_FaceDilate", 0.22f);
            t.UpdateMeshPadding();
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

        private static void Put(TextMeshProUGUI t, string s, Color c)
        {
            bool on = !string.IsNullOrEmpty(s);
            if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            if (!on) return;
            if (t.text != s) t.text = s;
            t.color = c;
        }

        // As late as can be: the view and the unit have both moved by then, and the frame must not trail behind.
        private static void Aim()
        {
            if (root == null || !root.activeSelf) return;
            Vector2 at;
            bool on = CockpitAim.Marked(out at);
            if (aim.gameObject.activeSelf != on) aim.gameObject.SetActive(on);
            if (on) aim.position = at;
        }

        internal static void Draw()
        {
            bool hud = SceneSingleton<CombatHUD>.i != null && SceneSingleton<DynamicMap>.i != null;
            if (root != null && (scale != Plugin.TextSize.Value || (hud && !withHud))) { Object.Destroy(root); root = null; }
            bool playing = Menus.Active || (hud && !Busy && (Units.Plane != null || MapPad.Active));
            if (!playing) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (root == null && !Build()) return;
            if (!root.activeSelf) root.SetActive(true);

            Color hostile = ThemeManager.Active.ColorTheme.MapIconHostile, calm = ThemeManager.Active.ColorTheme.AllClear, warn = ThemeManager.Active.ColorTheme.Warning;
            bool map = DynamicMap.mapMaximized;
            MapPad.State mode = MapPad.Mode;

            string f = hud && !Busy && (Units.Plane != null || map) ? Filters.Current() : null;
            filter.rectTransform.anchorMin = filter.rectTransform.anchorMax = new Vector2(0.5f, map ? 0.875f : 0.86f);
            Put(filter, f == null ? null : "FILTER: " + f, warn);

            side.rectTransform.anchoredPosition = new Vector2(24f, Menus.Hangar ? -178f : -72f); // below the game's messages there, and elsewhere below its version
            string x = Pad.Label(Pad.Main), back = Pad.Label(Pad.B), send = Pad.Label(Pad.Second), panels = Pad.Label(Pad.Panels), jump = Pad.Label(Pad.LB) + " / " + Pad.Label(Pad.RB);
            string step = Pad.Before.Same(Pad.Left) && Pad.Next.Same(Pad.Right) && Pad.ZoomIn.Same(Pad.Above) && Pad.ZoomOut.Same(Pad.Below) ? "D-PAD next / zoom"
                : Pad.Label(Pad.Before) + " / " + Pad.Label(Pad.Next) + " next   " + Pad.Label(Pad.ZoomIn) + " / " + Pad.Label(Pad.ZoomOut) + " zoom";
            Put(side, !Plugin.Hints.Value || !Menus.Active || !withHud ? null
                : Menus.Sliding ? "LEFT / RIGHT fine\n" + jump + " coarse\n" + x + " done   " + back + " undo"
                : !Menus.Hangar ? null
                : Menus.InList ? x + " take   " + back + " close\n" + jump + " jump"
                : Menus.Carrying ? "D-PAD or L-STICK move\nLET GO of " + x + " to drop it\n" + back + " cancel"
                : Menus.Movable ? x + " remove\nHOLD " + x + " to move it\n" + back + " back"
                : Menus.Donating ? x + (Menus.OnSlider ? " adjust   " : " press   ") + back + " back\n" + Pad.Label(Pad.Y) + " to CONFIRM"
                : Menus.InRows ? x + " press   " + back + " back\n" + jump + " jump\nR-STICK turn" + Flight()
                : x + (Menus.OnSlider ? " adjust   " : " press   ") + back + " back\n" + jump + " aircraft\nR-STICK turn" + (Menus.OnPlane ? "\n" + Pad.Label(Pad.Details) + " details" : "") + Flight(), calm);
            Put(hints, !Plugin.Hints.Value || !(MapPad.Active || FilterWheel.Flying) ? null
                : FilterWheel.Flying ? "R-STICK choose   LET GO to set   " + Pad.Label(Pad.Cancel) + " cancel"
                : mode == MapPad.State.Panels ? "D-PAD move   " + x + " press   HOLD " + x + " only this one   " + back + " back"
                : mode == MapPad.State.Wheel ? "R-STICK choose   LET GO to set"
                : MapPad.Choosing ? x + (MapPad.Chosen(MapPad.Field) ? " choose aircraft" : " select airfield") + "   " + step + "   " + panels + " panels"
                : MapPad.Commands ? x + " select   " + send + " send here   HOLD " + send + " halt / go on   " + Pad.Label(Pad.Cancel) + " drop   " + step
                : x + " target   " + Pad.Label(Pad.Cancel) + " drop   " + step + "   HOLD " + Pad.Label(Pad.Filter) + " filters   " + panels + " panels", calm);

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
                Put(under, Units.Name(u) + "\n" + Units.Place(u), Units.Hostile(u) ? hostile : calm);
            }
            RectTransform framed = Menus.Active ? Menus.Lit : mode == MapPad.State.Panels ? Panels.Lit : null;
            bool lit = framed != null;
            light.gameObject.SetActive(lit);
            if (lit)
            {
                lightOrder.overrideSorting = true;
                lightOrder.sortingOrder = Mathf.Max(500, (Menus.Active ? Menus.ListLayer : 0) + 1); // in front of an open list
                edge.rectTransform.sizeDelta = Vector2.one * (Menus.Active && Menus.InList ? 2f : 10f); // rows stand close together there
                edge.color = Menus.Active && Menus.Sliding ? warn : Color.white;
                RectTransform t = framed;
                Rect part = Menus.Active ? Menus.Seen(t) : t.rect;
                light.position = Menus.OnScreen(t, part.center);
                Vector2 a = Menus.OnScreen(t, part.min), z = Menus.OnScreen(t, part.max);
                light.sizeDelta = new Vector2(Mathf.Abs(z.x - a.x), Mathf.Abs(z.y - a.y)) / light.lossyScale.x;
            }
            wheel.SetActive(FilterWheel.Open);
            if (FilterWheel.Open)
            {
                wheel.transform.position = map ? MapPad.Centre : new Vector3(Screen.width / 2f, Screen.height / 2f, 0f);
                for (int i = 0; i < slices.Count; i++)
                {
                    bool on = i == FilterWheel.Slice;
                    slices[i].color = on ? Color.Lerp(calm, Color.black, 0.45f) : new Color(0f, 0f, 0f, 0.8f);
                    words[i].color = on ? Color.white : calm;
                }
                int n = FilterWheel.Drops;
                Put(middle, FilterWheel.Slice < 0 ? "FILTER" : n == 0 ? "" : "drops " + n + (n == 1 ? " target" : " targets"), warn);
                middleBack.SetActive(middle.gameObject.activeSelf);
            }
        }
    }
}
