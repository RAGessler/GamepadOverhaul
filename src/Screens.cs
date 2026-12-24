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
        private static TextMeshProUGUI contact, filter, under, hints, middle;
        private static RectTransform cross, box, light;
        private static readonly List<Image> slices = new List<Image>();
        private static readonly List<TextMeshProUGUI> words = new List<TextMeshProUGUI>();
        private static GameObject wheel, middleBack;
        private static TMP_FontAsset font;
        private static float scale;

        // A menu is up, so the pad is not ours.
        internal static bool Busy { get { return GameplayUI.GameIsPaused || LeaderboardMenu.IsOpen() || NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField; } }

        private static bool Build()
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null) return false;
            TextMeshProUGUI like = hud.GetComponentInChildren<TextMeshProUGUI>(true);
            if (like == null) return false;
            font = like.font;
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

            contact = Text(root.transform, 34f, new Vector2(0.5f, 0.8f));
            filter = Text(root.transform, 30f, new Vector2(0.5f, 0.76f));
            hints = Text(root.transform, 28f, new Vector2(0.5f, 0.025f));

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
            under.alignment = TextAlignmentOptions.Left;
            under.rectTransform.pivot = new Vector2(0f, 0.5f);
            under.rectTransform.anchoredPosition = new Vector2(26f, 0f);
            light = Holder("Highlight");
            Image edge = Picture(light, Color.white);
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

        internal static void Draw()
        {
            if (root != null && scale != Plugin.TextSize.Value) { Object.Destroy(root); root = null; }
            bool playing = SceneSingleton<CombatHUD>.i != null && SceneSingleton<DynamicMap>.i != null && !Busy && (Contacts.Plane != null || MapPad.Active);
            if (!playing) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (root == null && !Build()) return;
            if (!root.activeSelf) root.SetActive(true);

            Color hostile = ThemeManager.Active.ColorTheme.MapIconHostile, calm = ThemeManager.Active.ColorTheme.AllClear, warn = ThemeManager.Active.ColorTheme.Warning;
            bool map = DynamicMap.mapMaximized;
            MapPad.State mode = MapPad.Mode;

            string line = null; Color colour = hostile;
            if (Contacts.Note != null && Time.unscaledTime < Contacts.NoteUntil) { line = Contacts.Note; colour = calm; }
            else if (Plugin.ContactsOn.Value && Time.unscaledTime < Contacts.NewUntil)
            {
                Unit u = Contacts.Top();
                if (u != null)
                {
                    int more = Contacts.Fresh.FindAll(c => !c.Taken).Count - 1;
                    line = "NEW: " + Contacts.Name(u) + ", " + Contacts.Place(u) + (more > 0 ? "  +" + more : "");
                }
            }
            contact.rectTransform.anchorMin = contact.rectTransform.anchorMax = new Vector2(0.5f, map ? 0.875f : 0.86f);
            Put(contact, line, colour);

            string f = Filters.Current();
            filter.rectTransform.anchorMin = filter.rectTransform.anchorMax = new Vector2(0.5f, map ? 0.835f : 0.9f);
            Put(filter, f == null ? null : "FILTER: " + f, warn);

            Put(hints, !Plugin.Hints.Value || !MapPad.Active ? null
                : mode == MapPad.State.Panels ? "D-PAD move   X press   HOLD X only this one   B back"
                : mode == MapPad.State.Wheel ? "R-STICK choose   LET GO to set"
                : MapPad.Choosing ? (MapPad.Chosen(MapPad.Field) ? "X choose aircraft" : "X select airfield") + "   D-PAD next / zoom   R-STICK CLICK panels"
                : "X target   B drop   D-PAD next / zoom   HOLD LEFT filters   R-STICK CLICK panels", calm);

            // The game frames its own targets, with their figures. No second frame on top of that.
            bool target = MapPad.Under != null && SceneSingleton<CombatHUD>.i.IsTargetSelected(MapPad.Under.unit);
            cross.gameObject.SetActive(mode == MapPad.State.Map && !target);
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
                Put(under, Contacts.Name(u) + "\n" + Contacts.Place(u), Contacts.Hostile(u) ? hostile : calm);
            }
            bool lit = mode == MapPad.State.Panels && Panels.Lit != null;
            light.gameObject.SetActive(lit);
            if (lit)
            {
                RectTransform t = Panels.Lit;
                light.position = t.TransformPoint(t.rect.center);
                light.sizeDelta = Vector2.Scale(t.rect.size, new Vector2(t.lossyScale.x / light.lossyScale.x, t.lossyScale.y / light.lossyScale.y));
            }
            wheel.SetActive(mode == MapPad.State.Wheel);
            if (mode == MapPad.State.Wheel)
            {
                wheel.transform.position = MapPad.Centre;
                for (int i = 0; i < slices.Count; i++)
                {
                    bool on = i == MapPad.Slice;
                    slices[i].color = on ? calm : new Color(0f, 0f, 0f, 0.8f);
                    words[i].color = on ? Color.black : calm;
                }
                int n = MapPad.Dropped;
                Put(middle, MapPad.Slice < 0 ? "FILTER" : n == 0 ? "" : "drops " + n + (n == 1 ? " target" : " targets"), warn);
                middleBack.SetActive(middle.gameObject.activeSelf);
            }
        }
    }
}
