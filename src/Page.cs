using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GamepadOverhaul
{
    // This mod's settings as one more page of the game's own, put together from the parts of its Gameplay page.
    internal static class Page
    {
        private const string Tab = "GamepadOverhaulButton";
        private sealed class Row
        {
            internal string Text;
            internal ConfigEntryBase Entry;
            internal float Least, Most;                 // for a slider in steps of five percent
            internal Func<float, string> Says = Logic.Percent;
            internal bool Look;                         // for the list of the kinds of controller
            internal bool Ticks { get { return Entry is ConfigEntry<bool> || Entry is ConfigEntry<NintendoButtons>; } }
            internal string Name { get { return "GamepadOverhaul " + Entry.Definition.Section + " " + Entry.Definition.Key; } }
        }
        private static Row Share(string text, ConfigEntry<float> e, float least, float most) { return new Row { Text = text, Entry = e, Least = least, Most = most }; }
        private static Row Tick(string text, ConfigEntryBase e) { return new Row { Text = text, Entry = e }; }
        private static Row[] left, right;
        private static IEnumerable<Row> Rows { get { return left.Concat(right); } }
        private static void List()
        {
            left = new[]
            {
                Share("Map Sensitivity", Plugin.MapSpeed, 0.3f, 3f), Share("Map Target Slowdown", Plugin.MapSlow, 0f, 1f), Share("Map Target Snap", Plugin.MapSnap, 0f, 1.5f),
                Share("View Target Slowdown", Plugin.LookSlow, 0f, 1f), Share("View Target Snap", Plugin.LookSnap, 0f, 1f),
                Tick("Highlight Target in View", Plugin.LookMark), Tick("Prioritize Centered Target", Plugin.Closest)
            };
            right = new[]
            {
                new Row { Text = "Button Icons", Entry = Plugin.Look, Look = true }, Tick("Swap A/B and X/Y (Nintendo)", Plugin.Places),
                Tick("Show Button Prompts", Plugin.Hints), Share("Text Scaling", Plugin.TextSize, 0.6f, 2.5f),
                Tick("In-Flight Filter Wheel", Plugin.FlightWheel),
                new Row { Text = "Filter Wheel Horizontal", Entry = Plugin.WheelAcross, Least = -1f, Most = 1f, Says = v => Logic.Side(v, "Left", "Right") },
                new Row { Text = "Filter Wheel Vertical", Entry = Plugin.WheelUp, Least = -1f, Most = 1f, Says = v => Logic.Side(v, "Down", "Up") },
                Tick("Right Stick Nozzle Control", Plugin.NozzlesOn), Tick("Map Unit Orders", Plugin.OrdersOn)
            };
        }

        private static GameObject page;                 // as it is before it is opened, kept out of sight
        private static GameObject open;
        private static readonly Dictionary<Row, Action> show = new Dictionary<Row, Action>();
        private static bool showing;
        private static float placed = -9f;
        // The wheel shows where it goes: with the frame on what moves it, and for a moment after the mouse has.
        internal static bool Placing { get { return open != null && (Time.unscaledTime < placed + 2f || (Menus.Active && Menus.Lit != null && movers.Any(m => m != null && Menus.Lit.IsChildOf(m)))); } }
        internal static string Placed { get { return Logic.Side(Plugin.WheelAcross.Value, "Left", "Right") + "\n" + Logic.Side(Plugin.WheelUp.Value, "Down", "Up"); } }
        private static readonly List<Transform> movers = new List<Transform>();
        private static float unsaved = -1f, sure, nextLook;
        private static TMP_Text again;

        [HarmonyPatch(typeof(SettingsMenu), "Start")]
        private static class Opens
        {
            private static void Prefix(SettingsMenu __instance)
            {
                try { AddTab(__instance); }
                catch (Exception ex) { Plugin.Log.LogError(ex); }
            }
        }
        private static void AddTab(SettingsMenu menu)
        {
            SettingsMenuButton[] tabs = menu.GetComponentsInChildren<SettingsMenuButton>(true);
            if (tabs.Any(t => t.name == Tab)) return;
            SettingsMenuButton parts = tabs.FirstOrDefault(t => t.MenuPrefab != null && t.MenuPrefab.GetComponent<GameplayMenu>() != null);
            SettingsMenuButton after = tabs.FirstOrDefault(t => t.MenuPrefab != null && t.MenuPrefab.GetComponent<ControlsMenu>() != null) ?? parts;
            if (parts == null) { Plugin.Log.LogWarning("No page for the settings: this version of the game has another settings menu"); return; }
            if (page == null)
            {
                GraphicsMenu graphics = tabs.Where(t => t.MenuPrefab != null).Select(t => t.MenuPrefab.GetComponent<GraphicsMenu>()).FirstOrDefault(m => m != null);
                Build(parts.MenuPrefab, after.gameObject, graphics == null ? null : (TMP_Dropdown)AccessTools.Field(typeof(GraphicsMenu), "shadowDetailDropdown").GetValue(graphics));
            }
            GameObject tab = Object.Instantiate(after.gameObject, after.transform.parent);
            tab.name = Tab;
            tab.transform.SetSiblingIndex(after.transform.GetSiblingIndex() + 1);
            tab.GetComponentInChildren<TMP_Text>(true).text = "GAMEPAD";
            tab.GetComponent<SettingsMenuButton>().MenuPrefab = page;
        }

        private static Transform Part(Transform of, string name)
        {
            Transform t = of.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            if (t == null) throw new Exception("the game's settings page has no " + name);
            return t;
        }
        private static void Build(GameObject from, GameObject button, TMP_Dropdown drop)
        {
            if (drop == null) throw new Exception("the game's settings have no list to go by");
            List();
            GameObject shelf = new GameObject("GamepadOverhaul settings");
            shelf.SetActive(false); // nothing on it comes to life, so the game's own page does not start working
            shelf.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(shelf);
            try
            {
                GameObject made = Object.Instantiate(from, shelf.transform);
                made.name = "GamepadOverhaulSettings";
                Object.DestroyImmediate(made.GetComponent<GameplayMenu>());
                Transform top = Part(made.transform, "UnitsPanel"), a = Part(made.transform, "CameraPanel"), b = Part(made.transform, "KillFeedPanel");
                Transform bar = Part(a, "FieldOfView"), tick = Part(a, "HitMarkers"), title = Part(b, "Title");
                bar.SetParent(shelf.transform, false); tick.SetParent(shelf.transform, false); title.SetParent(shelf.transform, false);
                Empty(a); Empty(b);
                Transform a2 = Object.Instantiate(a.gameObject, a.parent).transform, b2 = Object.Instantiate(b.gameObject, b.parent).transform;
                a2.name = Mine + "SlicePanel"; b2.name = Mine + "ButtonPanel";
                Transform c2 = Object.Instantiate(b.gameObject, b.parent).transform;
                c2.name = Mine + "IconPanel";
                Presets(a2, b2, title, button);
                IconPage(c2, title, button);
                Fill(a, "MAP AND TARGETING", left, title, bar, tick, button, drop);
                Fill(b, "CONTROLLER SETTINGS", right, title, bar, tick, button, drop);
                Part(top, "UnitsHeader").GetComponent<TMP_Text>().text = "GAMEPAD OVERHAUL " + Plugin.Version;
                Transform old = Part(top, "UnitsDropdown");
                // In the place of the list of units, which the page keeps in the middle.
                Object.DestroyImmediate(old.GetComponent<Dropdown>());
                Object.DestroyImmediate(old.GetComponent<Image>());
                Empty(old);
                GameObject reset = Object.Instantiate(button, old);
                reset.name = "GamepadOverhaulDefaults";
                Object.DestroyImmediate(reset.GetComponent<SettingsMenuButton>());
                RectTransform r = (RectTransform)reset.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(190f, 0f);
                r.sizeDelta = new Vector2(360f, 40f);
                TMP_Text says = reset.GetComponentInChildren<TMP_Text>(true);
                says.text = Restore;
                says.textWrappingMode = TextWrappingModes.NoWrap;
                foreach (string n in new[] { "Presets|Filter Wheel Presets|-190", "Leave|< Back to Gamepad Settings|0" })
                {
                    string[] p = n.Split('|');
                    RectTransform k = (RectTransform)Press(button, old, p[0], p[1], 0f, 0f, 360f, 40f).transform;
                    k.anchorMin = k.anchorMax = k.pivot = new Vector2(0.5f, 0.5f);
                    k.anchoredPosition = new Vector2(int.Parse(p[2]), 0f);
                }
                page = made;
            }
            finally { if (page == null) Object.Destroy(shelf); }
        }
        private const string Restore = "Restore Defaults";

        // ---- the filters on the wheel, in the place of the settings ----

        private const string Mine = "GamepadOverhaul ";
        private static readonly string[] typeNames = { "Aircraft", "Buildings", "Ground", "Missiles", "Ships" };
        private static int slot;
        private static readonly Color lit = new Color(0.4f, 0.85f, 0.45f);
        private static GameObject Press(GameObject button, Transform on, string name, string says, float x, float y, float wide, float high)
        {
            GameObject g = Object.Instantiate(button, on);
            g.name = Mine + name;
            Object.DestroyImmediate(g.GetComponent<SettingsMenuButton>());
            Put(g, x, y, wide, high);
            TMP_Text t = g.GetComponentInChildren<TMP_Text>(true);
            t.text = says; t.textWrappingMode = TextWrappingModes.NoWrap;
            return g;
        }
        private static void Put(GameObject g, float x, float y, float wide, float high)
        {
            RectTransform r = (RectTransform)g.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(wide, high);
        }
        private static Transform Board(Transform panel, string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(panel, false);
            g.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform r = (RectTransform)g.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = r.anchoredPosition = Vector2.zero;
            return r;
        }
        private static void Heading(Transform title, Transform on, string says, float y)
        {
            GameObject g = Object.Instantiate(title.gameObject, on);
            g.name = "Title"; Put(g, 0f, y, 540f, 30f);
            g.GetComponent<TMP_Text>().text = says;
        }
        private const float ListX = -153f, Row1 = -46f, Pitch = 62f;
        private static void Presets(Transform a, Transform b, Transform title, GameObject button)
        {
            Transform l = Board(a, "Slices"), r = Board(b, "Buttons");
            Heading(title, l, "WHEEL SLICES", -12f);
            for (int i = 0; i < Plugin.Presets.Length; i++) Press(button, l, "Slice " + i, "", 0f, 0f, 250f, 42f);
            Press(button, l, "Add", "+ Add Slice", 0f, 0f, 250f, 42f);
            GameObject dial = new GameObject(Mine + "Dial", typeof(RectTransform));
            dial.transform.SetParent(l, false);
            Put(dial, 138f, -62f - 62f * 3f - 21f, 0f, 0f);
            dial.transform.localScale = Vector3.one * 0.9f;
            Press(button, l, "Icon", "Change Icon", 138f, -452f, 250f, 42f);
            Press(button, l, "Reset", "Reset Slice", 138f, -506f, 250f, 42f);
            Heading(title, r, "SIDE", -12f);
            float y = -46f;
            Grid(button, r, Logic.Sides, new[] { "Enemy", "Friendly" }, ref y);
            Heading(title, r, "UNIT TYPE", y - 6f); y -= 40f;
            Grid(button, r, Logic.Types, typeNames, ref y);
            Heading(title, r, "GROUND VEHICLES", y - 6f); y -= 40f;
            Grid(button, r, Logic.Kinds, Logic.Kinds, ref y);
            Heading(title, r, "MODE", y - 6f); y -= 40f;
            Grid(button, r, new[] { Logic.Laser, Logic.Hud }, new[] { "Lased Only", "Follow HUD" }, ref y);
        }
        private static void IconPage(Transform panel, Transform title, GameObject button)
        {
            Transform on = Board(panel, "Icons");
            Heading(title, on, "SLICE ICON", -12f);
            Press(button, on, "Icon " + Filters.Auto, "Auto", -134f, -46f, 256f, 42f);
            Press(button, on, "Icon " + Filters.ByName, "Name", 134f, -46f, 256f, 42f);
            for (int i = 0; i < Filters.Pictures.Length; i++) Press(button, on, "Icon " + Logic.Short0(Filters.Pictures[i]), "", -223.5f + i % 6 * 89.4f, -104f - i / 6 * 76f, 78f, 66f);
            Press(button, on, "Filters", "Back to Filters", 0f, -104f - (Filters.Pictures.Length + 5) / 6 * 76f - 10f, 256f, 42f);
        }
        private static void Grid(GameObject button, Transform on, string[] which, string[] says, ref float y)
        {
            for (int i = 0; i < which.Length; i++) Press(button, on, "Filter " + which[i], says[i], i % 2 == 0 ? -134f : 134f, y - i / 2 * 50f, 256f, 42f);
            y -= (which.Length + 1) / 2 * 50f;
        }
        private static Button Knob(GameObject on, string name, Action does)
        {
            Button k = Part(on.transform, Mine + name).GetComponent<Button>();
            k.onClick = new Button.ButtonClickedEvent();
            k.onClick.AddListener(delegate { does(); });
            return k;
        }
        private static void UsePresets(GameObject on)
        {
            GameObject[] settings = { Part(on.transform, "CameraPanel").gameObject, Part(on.transform, "KillFeedPanel").gameObject, Part(on.transform, "GamepadOverhaulDefaults").gameObject, Part(on.transform, Mine + "Presets").gameObject };
            GameObject[] filters = { Part(on.transform, Mine + "SlicePanel").gameObject, Part(on.transform, Mine + "ButtonPanel").gameObject, Part(on.transform, Mine + "Leave").gameObject };
            TMP_Text head = Part(on.transform, "UnitsHeader").GetComponent<TMP_Text>(), undo = Part(on.transform, Mine + "Reset").GetComponentInChildren<TMP_Text>(true);
            string title = head.text;
            Graphic plain = Part(on.transform, Mine + "Add").GetComponent<Button>().targetGraphic;
            Color dull = plain.color;
            slot = 0;
            var paint = new List<Action>();
            Action draw = delegate { foreach (Action p in paint) p(); };
            GameObject iconPanel = Part(on.transform, Mine + "IconPanel").gameObject;
            Action<bool> choose = delegate(bool to) { iconPanel.SetActive(to); filters[1].SetActive(!to); };
            Action<bool> turn = delegate(bool to)
            {
                iconPanel.SetActive(false);
                foreach (GameObject g in settings) g.SetActive(!to);
                foreach (GameObject g in filters) g.SetActive(to);
                head.text = to ? "FILTER WHEEL PRESETS" : title;
                draw();
            };
            var places = new List<Button>();
            Knob(on, "Presets", delegate { turn(true); Menus.Onto(places[slot].gameObject); });
            Knob(on, "Leave", delegate { turn(false); });
            Material light = Screens.Additive;
            foreach (string one in new[] { Filters.Auto, Filters.ByName }.Concat(Filters.Pictures))
            {
                string which = Logic.Short0(one);
                Button k = Knob(on, "Icon " + which, delegate { Plugin.Icons[slot].Value = which; draw(); });
                Sprite s = one == which ? null : Filters.Picture(one);
                if (s != null)
                {
                    Image i = Screens.Picture(k.transform, new Color(0.9f, 0.9f, 0.9f));
                    i.sprite = s; i.preserveAspect = true;
                    if (light != null) i.material = light;
                    i.rectTransform.sizeDelta = new Vector2(52f, 52f);
                }
                paint.Add(delegate { k.targetGraphic.color = Filters.IconOf(slot) == which ? lit : dull; });
            }
            Knob(on, "Icon", delegate { choose(true); Menus.Onto(Part(on.transform, Mine + "Icon " + Filters.IconOf(slot)).gameObject); });
            Knob(on, "Filters", delegate { choose(false); });
            GameObject add = Knob(on, "Add", delegate
            {
                int n = Filters.Add();
                if (n < 0) return;
                slot = n;
                draw();
                Menus.Onto(places[n].gameObject);
            }).gameObject;
            Knob(on, "Reset", delegate { int was = slot; Filters.Reset(was); if (Filters.Added(was)) slot = Filters.Wheel[Filters.Wheel.Count - 1].Slot; draw(); });
            for (int i = 0; i < Plugin.Presets.Length; i++) { int mine = i; places.Add(Knob(on, "Slice " + i, delegate { slot = mine; draw(); })); }
            paint.Add(delegate
            {
                if (Filters.Wheel.All(p => p.Slot != slot)) slot = 0;
                int row = 0;
                for (int i = 0; i < places.Count; i++)
                {
                    Filters.Preset p = Filters.Wheel.FirstOrDefault(x => x.Slot == i);
                    places[i].gameObject.SetActive(p != null);
                    if (p == null) continue;
                    Put(places[i].gameObject, ListX, Row1 - Pitch * row++, 250f, 42f);
                    TMP_Text says = places[i].GetComponentInChildren<TMP_Text>(true);
                    if (!says.enableAutoSizing) { says.fontSizeMax = says.fontSize; says.fontSizeMin = 9f; says.enableAutoSizing = true; }
                    says.text = p.Name;
                    places[i].targetGraphic.color = i == slot ? lit : dull;
                }
                add.SetActive(Filters.CanAdd);
                if (Filters.CanAdd) Put(add, ListX, Row1 - Pitch * row++, 250f, 42f);
                undo.text = Filters.Added(slot) ? "Remove Slice" : "Reset Slice";
            });
            // The wheel as it will be, with the slice that is being changed lit up.
            Transform wheel = Part(on.transform, Mine + "Dial");
            Screens.Dial dial = null;
            int drawn = -1;
            paint.Add(delegate
            {
                if (dial == null || drawn != Filters.Changes) { Empty(wheel); dial = new Screens.Dial(wheel); drawn = Filters.Changes; }
                dial.Paint(Filters.Wheel.FindIndex(p => p.Slot == slot), -1, Color.clear);
            });
            foreach (string one in Logic.Sides.Concat(Logic.Types).Concat(Logic.Kinds).Concat(new[] { Logic.Laser, Logic.Hud }))
            {
                string which = one;
                Button k = Knob(on, "Filter " + which, delegate { Filters.Change(slot, which); draw(); });
                paint.Add(delegate { k.targetGraphic.color = Logic.Lit(Filters.Wheel.First(p => p.Slot == slot).On, which) ? lit : dull; });
            }
            turn(false);
        }
        private static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject); }
        private static void Fill(Transform panel, string name, Row[] rows, Transform title, Transform bar, Transform tick, GameObject button, TMP_Dropdown drop)
        {
            GameObject head = Object.Instantiate(title.gameObject, panel);
            head.name = "Title";
            head.GetComponent<TMP_Text>().text = name;
            foreach (Row row in rows)
            {
                GameObject g = Object.Instantiate(row.Ticks ? tick.gameObject : bar.gameObject, panel);
                g.name = row.Name;
                Text label = Part(g.transform, "Label").GetComponent<Text>();
                label.text = row.Text;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                Slider s = g.GetComponentInChildren<Slider>(true);
                if (row.Look)
                {
                    // One of the game's lists in the place of the slider.
                    RectTransform was = (RectTransform)s.transform, now = (RectTransform)Object.Instantiate(drop.gameObject, was.parent).transform;
                    now.name = "List";
                    now.SetSiblingIndex(was.GetSiblingIndex());
                    now.anchorMin = was.anchorMin; now.anchorMax = was.anchorMax; now.pivot = was.pivot;
                    now.anchoredPosition = was.anchoredPosition; now.sizeDelta = new Vector2(was.sizeDelta.x, 40f);
                    now.GetComponent<TMP_Dropdown>().onValueChanged = new TMP_Dropdown.DropdownEvent();
                    Object.DestroyImmediate(s.gameObject);
                    continue;
                }
                if (s != null) { s.onValueChanged = new Slider.SliderEvent(); s.gameObject.name = "Slider"; }
                Toggle t = g.GetComponentInChildren<Toggle>(true);
                if (t != null) { t.onValueChanged = new Toggle.ToggleEvent(); t.gameObject.name = "Toggle"; }
                if (row.Entry != Plugin.WheelUp) continue;
                // Both sliders at once, in a row like the others but with nothing else in it.
                GameObject line = Object.Instantiate(tick.gameObject, panel);
                line.name = Mine + "Place";
                Empty(line.transform);
                RectTransform k = (RectTransform)Press(button, line.transform, "Centre", "Reset Wheel Position", 0f, 0f, 320f, 38f).transform;
                k.anchorMin = k.anchorMax = k.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        [HarmonyPatch(typeof(SettingsMenu), "OpenMenu")]
        private static class Turns
        {
            private static readonly System.Reflection.FieldInfo sub = AccessTools.Field(typeof(SettingsMenu), "currentSubmenu");
            private static void Postfix(SettingsMenu __instance, SettingsMenuButton __0)
            {
                if (__0 == null || __0.name != Tab) return;
                GameObject now = (GameObject)sub.GetValue(__instance);
                if (now == null || now == open) return;
                try { open = now; Use(now); }
                catch (Exception ex) { Plugin.Log.LogError(ex); }
            }
        }
        private static void Use(GameObject on)
        {
            show.Clear();
            foreach (Row one in Rows)
            {
                Row row = one;
                Transform t = Part(on.transform, row.Name);
                Slider s = t.GetComponentInChildren<Slider>(true);
                Toggle c = row.Look ? null : t.GetComponentInChildren<Toggle>(true); // a list has some of its own
                if (c != null)
                {
                    show[row] = delegate { c.isOn = On(row.Entry); };
                    c.onValueChanged.AddListener(v => { if (!showing) Set(row, row.Entry is ConfigEntry<bool> ? (object)v : v ? NintendoButtons.SamePlaces : NintendoButtons.SameLetters); });
                    continue;
                }
                if (row.Look)
                {
                    TMP_Dropdown d = t.GetComponentInChildren<TMP_Dropdown>(true);
                    show[row] = delegate
                    {
                        // Auto says which controller it found, and that may change.
                        List<string> names = Enum.GetValues(typeof(PadLook)).Cast<PadLook>().Select(l => Logic.Called(l, Kind.Now)).ToList();
                        if (!d.options.Select(o => o.text).SequenceEqual(names)) { d.ClearOptions(); d.AddOptions(names); }
                        d.SetValueWithoutNotify((int)Plugin.Look.Value);
                    };
                    d.onValueChanged.AddListener(v => { if (!showing) Set(row, (PadLook)v); });
                    continue;
                }
                Text says = Part(t, "sliderLabel").GetComponent<Text>();
                says.horizontalOverflow = HorizontalWrapMode.Overflow;
                showing = true;
                s.wholeNumbers = true;
                s.minValue = Steps(row.Least);
                s.maxValue = Steps(row.Most);
                showing = false;
                show[row] = delegate
                {
                    s.value = Steps(((ConfigEntry<float>)row.Entry).Value);
                    says.text = row.Says(((ConfigEntry<float>)row.Entry).Value);
                };
                s.onValueChanged.AddListener(v => { if (!showing) Set(row, v / 20f); });
            }
            Button all = Part(on.transform, "GamepadOverhaulDefaults").GetComponent<Button>();
            all.onClick = new Button.ButtonClickedEvent();
            again = all.GetComponentInChildren<TMP_Text>(true);
            sure = 0f;
            all.onClick.AddListener(delegate
            {
                if (Time.unscaledTime > sure) { sure = Time.unscaledTime + 4f; again.text = "Press Again to Confirm"; return; }
                sure = 0f;
                foreach (Row row in Rows) Set(row, row.Entry.DefaultValue);
                foreach (ConfigEntry<string> p in Plugin.Presets.Concat(Plugin.Icons)) p.Value = (string)p.DefaultValue;
                placed = -9f;
            });
            movers.Clear();
            foreach (Row row in Rows) if (row.Entry == Plugin.WheelAcross || row.Entry == Plugin.WheelUp) movers.Add(Part(on.transform, row.Name));
            movers.Add(Part(on.transform, Mine + "Place"));
            Knob(on, "Centre", delegate { foreach (Row row in Rows) if (row.Entry == Plugin.WheelAcross || row.Entry == Plugin.WheelUp) Set(row, row.Entry.DefaultValue); });
            UsePresets(on);
            Show();
        }
        private static int Steps(float v) { return Mathf.RoundToInt(v * 20f); }
        private static bool On(ConfigEntryBase e) { ConfigEntry<bool> b = e as ConfigEntry<bool>; return b != null ? b.Value : ((ConfigEntry<NintendoButtons>)e).Value == NintendoButtons.SamePlaces; }
        private static void Show()
        {
            showing = true;
            try { foreach (Action a in show.Values) a(); }
            finally { showing = false; }
        }
        // At once in the game, in the file when it has settled: a slider goes through many values.
        private static void Set(Row row, object to)
        {
            ConfigFile file = row.Entry.ConfigFile;
            bool each = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false;
            try { row.Entry.BoxedValue = to; }
            finally { file.SaveOnConfigSet = each; }
            unsaved = Time.unscaledTime;
            if (row.Entry == Plugin.WheelAcross || row.Entry == Plugin.WheelUp) placed = Time.unscaledTime;
            if (row.Look || row.Entry == Plugin.Places) Kind.Again();
            Show();
        }

        internal static void Tick()
        {
            if (unsaved >= 0f && (open == null || Time.unscaledTime > unsaved + 0.7f)) Save();
            if (open == null || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.3f;
            Show(); // which controller it is may have changed
            if (again != null) again.text = Time.unscaledTime < sure ? "Press Again to Confirm" : Restore;
        }
        internal static void Save()
        {
            if (unsaved < 0f) return;
            unsaved = -1f;
            Plugin.Look.ConfigFile.Save();
        }
    }
}
