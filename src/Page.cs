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
            internal string Text, Key;
            internal ConfigEntryBase Entry;             // this mod's own. Null: the setting is the game's
            internal Func<object> Get;
            internal Action<object> Put;
            internal float Least, Most;                 // for a slider in steps of five percent
            internal Func<List<string>> Names;          // for a list: what there is to choose from, by number
            internal bool Look { get { return Names != null; } }
            internal bool Ticks;
            internal bool Time;                         // in seconds, not percent
            internal Func<bool> Can;                    // for a tick that only some controllers have a use for. Null: always
            internal string Name { get { return "GamepadOverhaul " + Key; } }
        }
        private static Row Own(string text, ConfigEntryBase e) { return new Row { Text = text, Entry = e, Key = e.Definition.Section + " " + e.Definition.Key, Get = () => e.BoxedValue, Put = v => Put(e, v) }; }
        private static Row Share(string text, ConfigEntry<float> e, float least, float most) { Row r = Own(text, e); r.Least = least; r.Most = most; return r; }
        private static Row Tick(string text, ConfigEntry<bool> e) { Row r = Own(text, e); r.Ticks = true; return r; }
        private static Row List(string text, ConfigEntryBase e, Func<List<string>> names)
        {
            Row r = Own(text, e);
            r.Names = names; r.Get = () => Convert.ToInt32(e.BoxedValue); r.Put = v => Put(e, Enum.ToObject(e.SettingType, v));
            return r;
        }
        // One of the game's own settings that matter on a gamepad, so that they are all in one place. It is the same one as
        // on the game's page, not a copy: what is changed here is changed there, and saved where the game saves it.
        private static Row Game(string text, string field, string saved)
        {
            System.Reflection.FieldInfo f = AccessTools.Field(typeof(PlayerSettings), field);
            if (f == null) throw new Exception("the game has no setting " + field);
            return new Row { Text = text, Key = "Game " + saved, Ticks = f.FieldType == typeof(bool), Get = () => f.GetValue(null), Put = v =>
            {
                if (Equals(f.GetValue(null), v)) return;
                f.SetValue(null, v);
                if (v is float) PlayerPrefs.SetFloat(saved, (float)v); else PlayerPrefs.SetInt(saved, v is bool ? ((bool)v ? 1 : 0) : (int)v);
                unsaved = Time.unscaledTime;
            } };
        }
        private static Row Game(string text, string field, string saved, float least, float most) { Row r = Game(text, field, saved); r.Least = least; r.Most = most; return r; }
        private static Row[] left, right, timing;
        private static IEnumerable<Row> Rows { get { return left.Concat(right).Concat(timing); } }
        private static void List()
        {
            Row places = Own("Swap A/B and X/Y (Nintendo)", Plugin.Places);
            places.Ticks = true; places.Can = () => Kind.Now == PadLook.Nintendo; places.Get = () => Plugin.Places.Value == NintendoButtons.SamePlaces; places.Put = v => Put(Plugin.Places, (bool)v ? NintendoButtons.SamePlaces : NintendoButtons.SameLetters);
            // The game's Allow Controller Menu Navigation and this mod's frame are one question: who moves through the menus?
            Row game = Game("", "controllerMenuNavigation", "ControllerMenuNavigation");
            Row menus = new Row { Text = "Menu Navigation", Key = "Menus Navigation", Names = () => new List<string> { "Highlight Frame", "Game Default", "Off" }, Get = () => !PlayerSettings.controllerMenuNavigation ? 2 : Plugin.MenusOn.Value ? 0 : 1,
                Put = v => { game.Put((int)v != 2); if ((int)v != 2) Put(Plugin.MenusOn, (int)v == 0); } };
            Row radial = Game("Radial Menu", "radialControl", "RadialControl");
            radial.Names = () => new List<string> { "Axis", "Mouse", "Buttons" };
            left = new[]
            {
                Share("Map Sensitivity", Plugin.MapSpeed, 0.3f, 3f), Share("Map Target Slowdown", Plugin.MapSlow, 0f, 1f), Share("Map Target Snap", Plugin.MapSnap, 0f, 1.5f),
                Tick("Map Unit Orders", Plugin.OrdersOn), Tick("Gamepad Map Controls", Plugin.MapOn), Game("Weapon Safety Lock on Map", "menuWeaponSafety", "MenuWeaponSafety"),
                Game("View Motion Sensitivity", "viewSensitivity", "ViewSensitivity", 0.1f, 1f), Game("View Smoothing", "viewSmoothing", "ViewSmoothing", 0f, 1f), Game("Invert Pitch for View Controls", "viewInvertPitch", "ViewInvertPitch"),
                Share("View Target Slowdown", Plugin.LookSlow, 0f, 1f), Share("View Target Snap", Plugin.LookSnap, 0f, 1f),
                Tick("Highlight Target in View", Plugin.LookMark), Tick("Prioritize Centered Target", Plugin.Closest)
            };
            right = new[]
            {
                // Auto says which controller it found, and that may change.
                List("Button Icons", Plugin.Look, () => Enum.GetValues(typeof(PadLook)).Cast<PadLook>().Select(l => Logic.Called(l, Kind.Now)).ToList()), places, Tick("Accept with A or Cross", Plugin.AcceptWithA),
                Tick("Show Button Prompts", Plugin.Hints), Share("Gamepad Text Scaling", Plugin.TextSize, 0.6f, 2.5f), menus,
                Tick("In-Flight Filter Wheel", Plugin.FlightWheel), radial, List("Wheel Selection", Plugin.WheelSelection, () => new List<string> { "Hold Stick", "Flick Stick" }),
                Tick("High Contrast Wheels", Plugin.ClearWheels), Share("Wheel Size", Plugin.WheelSize, 1f, 1.5f),
                Tick("Right Stick Nozzle Control", Plugin.NozzlesOn), Game("Invert Collective Throttle", "invertCollective", "InvertCollective")
            };
            timing = new[] { Share("Double Tap Time", Plugin.DoubleTap, 0.15f, 0.5f), Game("Button Hold Delay", "pressDelay", "PressDelay", 0.05f, 1.25f) };
            foreach (Row r in timing) r.Time = true;
        }
        // The settings are up. Whoever turns the frame off there on a gamepad can still turn it on again.
        private static SettingsMenu shown;
        internal static bool Open { get { return shown != null && shown.isActiveAndEnabled; } }

        private static GameObject page;                 // as it is before it is opened, kept out of sight
        private static GameObject open;
        private static readonly Dictionary<Row, Action> show = new Dictionary<Row, Action>();
        private static bool showing;
        private static GameObject knob;                 // a button like the game's, to make others from
        private static float unsaved = -1f, sure, nextLook;
        private static TMP_Text again;

        [HarmonyPatch(typeof(SettingsMenu), "Start")]
        private static class Opens
        {
            private static void Prefix(SettingsMenu __instance)
            {
                shown = __instance;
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
                Transform a3 = Object.Instantiate(a.gameObject, a.parent).transform, b3 = Object.Instantiate(b.gameObject, b.parent).transform;
                a3.name = Mine + "SpotPanel"; b3.name = Mine + "BindPanel";
                Presets(a2, b2, title, button);
                Binds(a3, b3, title, button, bar, tick, drop);
                IconPage(c2, title, button);
                Fill(a, "MAP AND TARGETING", left, title, bar, tick, drop);
                Fill(b, "CONTROLLER SETTINGS", right, title, bar, tick, drop);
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
                r.anchoredPosition = new Vector2(441f, 0f);
                r.sizeDelta = new Vector2(284f, 40f);
                TMP_Text says = reset.GetComponentInChildren<TMP_Text>(true);
                says.text = Restore;
                says.textWrappingMode = TextWrappingModes.NoWrap;
                foreach (string n in new[] { "Presets|Filter Wheel Presets|-147", "Position|Filter Wheel Position|147", "Binds|Extra Button Binds|-441", "Leave|< Back to Gamepad Settings|0" })
                {
                    string[] p = n.Split('|');
                    RectTransform k = (RectTransform)Press(button, old, p[0], p[1], 0f, 0f, p[0] == "Leave" ? 360f : 284f, 40f).transform;
                    k.anchorMin = k.anchorMax = k.pivot = new Vector2(0.5f, 0.5f);
                    k.anchoredPosition = new Vector2(int.Parse(p[2]), 0f);
                }
                knob = Object.Instantiate(button, shelf.transform);
                page = made;
            }
            finally { if (page == null) Object.Destroy(shelf); }
        }
        private const string Restore = "Restore Mod Defaults";

        // ---- the filters on the wheel, in the place of the settings ----

        private const string Mine = "GamepadOverhaul ";
        internal static readonly string[] TypeNames = { "Aircraft", "Buildings", "Ground", "Missiles", "Ships" };
        private static int slot;
        private static readonly Color lit = new Color(0.4f, 0.85f, 0.45f);
        internal static GameObject Press(GameObject button, Transform on, string name, string says, float x, float y, float wide, float high)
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
            Grid(button, r, Logic.Types, TypeNames, ref y);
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
        // One that stands at the bottom of a screen of its own.
        internal static void Knob(GameObject g, float x, Action does)
        {
            RectTransform r = (RectTransform)g.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f); r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, 40f);
            Button k = g.GetComponent<Button>();
            k.onClick = new Button.ButtonClickedEvent();
            k.onClick.AddListener(delegate { does(); });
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
            GameObject filterPanel = Part(on.transform, Mine + "ButtonPanel").gameObject;
            TMP_Text undo = Part(on.transform, Mine + "Reset").GetComponentInChildren<TMP_Text>(true);
            Graphic plain = Part(on.transform, Mine + "Add").GetComponent<Button>().targetGraphic;
            Color dull = plain.color;
            slot = 0;
            var paint = new List<Action>();
            Action draw = delegate { foreach (Action p in paint) p(); };
            GameObject iconPanel = Part(on.transform, Mine + "IconPanel").gameObject;
            Action<bool> choose = delegate(bool to) { iconPanel.SetActive(to); filterPanel.SetActive(!to); };
            var places = new List<Button>();
            Knob(on, "Presets", delegate { Turn(on, 1); draw(); Menus.Onto(places[slot].gameObject); });
            Knob(on, "Leave", delegate { Turn(on, 0); });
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
            draw();
        }
        // Which of its three sides the page shows: the settings, the filters on the wheel or the extra binds.
        private static readonly string[][] sides =
        {
            new[] { "CameraPanel", "KillFeedPanel", "GamepadOverhaulDefaults", Mine + "Presets", Mine + "Position", Mine + "Binds" },
            new[] { Mine + "SlicePanel", Mine + "ButtonPanel" }, new[] { Mine + "SpotPanel", Mine + "BindPanel" }
        };
        private static void Turn(GameObject on, int side)
        {
            Part(on.transform, Mine + "IconPanel").gameObject.SetActive(false);
            for (int i = 0; i < sides.Length; i++) foreach (string s in sides[i]) Part(on.transform, s).gameObject.SetActive(i == side);
            Part(on.transform, Mine + "Leave").gameObject.SetActive(side != 0);
            Part(on.transform, "UnitsHeader").GetComponent<TMP_Text>().text = side == 0 ? "GAMEPAD OVERHAUL " + Plugin.Version : side == 1 ? "FILTER WHEEL PRESETS" : "EXTRA BUTTON BINDS";
        }

        // ---- what a double tap and a hold do, button by button ----

        private static TMP_Text Line(Transform title, Transform on, string name, string says, float x, float y, float wide, float high, TextAlignmentOptions how, float size)
        {
            GameObject g = Object.Instantiate(title.gameObject, on);
            g.name = Mine + name; Put(g, x, y, wide, high);
            TMP_Text t = g.GetComponent<TMP_Text>();
            t.text = says; t.raycastTarget = false; t.alignment = how; t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = 9f; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Truncate;
            return t;
        }
        private static void Binds(Transform a, Transform b, Transform title, GameObject button, Transform bar, Transform tick, TMP_Dropdown drop)
        {
            Transform l = Board(a, "Spots"), r = Board(b, "Binds");
            Heading(title, l, "BUTTON", -12f);
            for (int i = 0; i < Extras.Spots.Length; i++)
            {
                // Two beside each other, with its picture on the left. The parts of a touchpad have none and share the last
                // row, as they lie on the pad.
                Extras.Spot s = Extras.Spots[i];
                int first = Array.FindIndex(Extras.Spots, x => x.Free);
                float x0 = s.Free ? (i - first - 1) * 178f : i % 2 == 0 ? -134f : 134f, y0 = -46f - (s.Free ? (first + 1) / 2 : i / 2) * 46f;
                TMP_Text t = Press(button, l, "Spot " + s.Name, s.Free ? s.Title.Replace("Touchpad", "Pad") : s.Title, x0, y0, s.Free ? 170f : 256f, 40f).GetComponentInChildren<TMP_Text>(true);
                t.margin = new Vector4(s.Free ? 4f : 44f, 0f, 4f, 0f);
                t.fontSizeMax = t.fontSize; t.fontSizeMin = 9f; t.enableAutoSizing = true;
            }
            Heading(title, l, "ACTIVE BINDS", -462f);
            Line(title, l, "Active", "", 0f, -496f, 524f, 180f, TextAlignmentOptions.TopLeft, 18f);
            Heading(title, r, "", -12f);
            string[] names = { "Tap", "Double Tap", "Hold" };
            for (int i = 0; i < 3; i++) Line(title, r, "Says " + i, names[i], -174f, -56f - i * 84f, 176f, 40f, TextAlignmentOptions.Left, 20f);
            Line(title, r, "Does", "", 92f, -56f, 340f, 40f, TextAlignmentOptions.Center, 20f);
            for (int i = 0; i < 3; i++)
            {
                GameObject g = Object.Instantiate(drop.gameObject, r);
                g.name = Mine + "Choice " + i; Put(g, 92f, -56f - i * 84f, 340f, 40f);
                g.GetComponent<TMP_Dropdown>().onValueChanged = new TMP_Dropdown.DropdownEvent();
                Line(title, r, "Why " + i, "", 92f, -56f - i * 84f, 340f, 40f, TextAlignmentOptions.Center, 16f);
            }
            Line(title, r, "Tip", "", 0f, -270f, 524f, 54f, TextAlignmentOptions.Center, 16f);
            Heading(title, r, "TIMING", -330f);
            for (int i = 0; i < timing.Length; i++) Put(Make(timing[i], r, bar, tick, drop), 0f, -362f - i * 50f, 524f, 48f);
            Line(title, r, "Note", "Extra binds work in flight. On a button with a double tap, a single tap waits for the Double Tap Time.", 0f, -474f, 524f, 60f, TextAlignmentOptions.Top, 16f);
            Heading(title, r, "NORMAL BINDS", -556f);
            Press(button, r, "Controls", "Open Control Bindings Menu", 0f, -592f, 420f, 42f);
        }
        // The buttons of the controller in the list of the binds: one of them may be called Back.
        internal static bool Names(GameObject g) { return g.name.StartsWith(Mine + "Spot "); }
        private static int spot;
        private static Action drawBinds;
        private static GameObject binds;
        private static void UseBinds(GameObject on)
        {
            Color dull = Part(on.transform, Mine + "Add").GetComponent<Button>().targetGraphic.color;
            Func<string, TMP_Text> text = n => Part(on.transform, Mine + n).GetComponent<TMP_Text>();
            TMP_Text head = Part(Part(on.transform, Mine + "BindPanel"), "Title").GetComponent<TMP_Text>(), does = text("Does"), tip = text("Tip"), active = text("Active");
            TMP_Text[] why = { null, text("Why 1"), text("Why 2") };
            TMP_Dropdown[] lists = { Part(on.transform, Mine + "Choice 0").GetComponent<TMP_Dropdown>(), Part(on.transform, Mine + "Choice 1").GetComponent<TMP_Dropdown>(), Part(on.transform, Mine + "Choice 2").GetComponent<TMP_Dropdown>() };
            Extras.Act[] acts = Extras.Acts;
            binds = Part(on.transform, Mine + "BindPanel").gameObject;
            var places = new List<Button>();
            var pictures = new List<Image>();
            bool drawing = false;
            Action draw = null;
            for (int i = 0; i < Extras.Spots.Length; i++)
            {
                int mine = i;
                Button k = Knob(on, "Spot " + Extras.Spots[i].Name, delegate { spot = mine; draw(); });
                places.Add(k);
                Image p = Screens.Picture(k.transform, Color.white);
                p.preserveAspect = true;
                p.rectTransform.anchorMin = p.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                p.rectTransform.anchoredPosition = new Vector2(26f, 0f); p.rectTransform.sizeDelta = new Vector2(30f, 30f);
                pictures.Add(p);
            }
            for (int i = 0; i < 3; i++)
            {
                int which = i;
                lists[i].onValueChanged.AddListener(delegate(int v)
                {
                    if (drawing) return;
                    Extras.Spot s = Extras.Spots[spot];
                    Put(which == 0 ? s.Once : which == 1 ? s.Twice : s.Long, v <= 0 ? "" : acts[v - 1].Id);
                    draw();
                });
            }
            draw = drawBinds = delegate
            {
                drawing = true;
                try
                {
                    var set = new List<string>();
                    for (int i = 0; i < places.Count; i++)
                    {
                        Extras.Spot s = Extras.Spots[i];
                        places[i].gameObject.SetActive(!s.Free || Touchpad.There);
                        places[i].targetGraphic.color = i == spot ? lit : dull;
                        places[i].GetComponentInChildren<TMP_Text>(true).text = s.Free ? Titled(s).Replace("Touchpad", "Pad") : Titled(s);
                        pictures[i].sprite = Pad.Picture(s.Key);
                        pictures[i].enabled = pictures[i].sprite != null;
                        if (s.Free && !Touchpad.There) continue;
                        if (s.OnOnce != null) set.Add(Titled(s) + ": " + s.OnOnce.Says);
                        if (s.OnTwice != null) set.Add("Double Tap " + Titled(s) + ": " + s.OnTwice.Says);
                        if (s.OnLong != null) set.Add("Hold " + Titled(s) + ": " + s.OnLong.Says);
                    }
                    active.text = set.Count == 0 ? "None" : string.Join("\n", set.ToArray());
                    if (Extras.Spots[spot].Free && !Touchpad.There) spot = 0;
                    Extras.Spot now = Extras.Spots[spot];
                    head.text = Titled(now).ToUpperInvariant();
                    does.text = now.Free ? "" : Extras.Tap(now);
                    string own = Extras.Held(now);
                    tip.text = Extras.Tip(now, Titled) ?? "";
                    for (int i = 0; i < 3; i++)
                    {
                        bool can = i == 0 ? now.Free : !now.Never && (i == 1 || !now.AtOnce);
                        lists[i].gameObject.SetActive(can);
                        if (i > 0) why[i].text = can ? "" : now.Never ? "Reserved for " + Extras.Called(now.Kept) : "No hold: works while held down";
                        if (lists[i].IsExpanded) continue;
                        List<string> names = new[] { i == 2 && own != null ? "Default (" + own + ")" : "None" }.Concat(acts.Select(a => a.Says)).ToList();
                        if (!lists[i].options.Select(o => o.text).SequenceEqual(names)) { lists[i].ClearOptions(); lists[i].AddOptions(names); }
                        lists[i].SetValueWithoutNotify(Array.IndexOf(acts, i == 0 ? now.OnOnce : i == 1 ? now.OnTwice : now.OnLong) + 1);
                    }
                }
                finally { drawing = false; }
            };
            Knob(on, "Controls", delegate { GameplayUI ui = SceneSingleton<GameplayUI>.i; if (ui != null) ui.menuCanvas.enabled = false; GameManager.controlMapper.Open(); }); // as the game's button does
            Knob(on, "Binds", delegate { Turn(on, 2); draw(); Menus.Onto(places[spot].gameObject); });
            draw();
        }
        // As it is called on the controller in hand.
        private static string Titled(Extras.Spot s) { return Logic.Name(s.Title, Kind.Now, Kind.Swapped); }
        private static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject); }
        private static void Fill(Transform panel, string name, Row[] rows, Transform title, Transform bar, Transform tick, TMP_Dropdown drop)
        {
            GameObject head = Object.Instantiate(title.gameObject, panel);
            head.name = "Title";
            head.GetComponent<TMP_Text>().text = name;
            // Closer together than the game has them, so that all of them are in the box.
            VerticalLayoutGroup lines = panel.GetComponent<VerticalLayoutGroup>();
            if (lines != null) lines.spacing = 0f;
            foreach (Row row in rows)
            {
                GameObject g = Make(row, panel, bar, tick, drop);
                RectTransform r = (RectTransform)g.transform;
                r.sizeDelta = new Vector2(r.sizeDelta.x, 47f);
                LayoutElement e = g.GetComponent<LayoutElement>() ?? g.AddComponent<LayoutElement>();
                e.minHeight = e.preferredHeight = 47f;
            }
        }
        private static GameObject Make(Row row, Transform panel, Transform bar, Transform tick, TMP_Dropdown drop)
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
                return g;
            }
            if (s != null) { s.onValueChanged = new Slider.SliderEvent(); s.gameObject.name = "Slider"; }
            Toggle t = g.GetComponentInChildren<Toggle>(true);
            if (t != null) { t.onValueChanged = new Toggle.ToggleEvent(); t.gameObject.name = "Toggle"; }
            return g;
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
                    Text named = Part(t, "Label").GetComponent<Text>();
                    Color full = named.color;
                    show[row] = delegate
                    {
                        c.isOn = (bool)row.Get();
                        if (row.Can == null) return;
                        c.interactable = row.Can();
                        named.color = c.interactable ? full : new Color(full.r, full.g, full.b, full.a * 0.4f);
                    };
                    c.onValueChanged.AddListener(v => { if (!showing) Set(row, v); });
                    continue;
                }
                if (row.Look)
                {
                    TMP_Dropdown d = t.GetComponentInChildren<TMP_Dropdown>(true);
                    show[row] = delegate
                    {
                        List<string> names = row.Names();
                        if (!d.options.Select(o => o.text).SequenceEqual(names)) { d.ClearOptions(); d.AddOptions(names); }
                        if (!d.IsExpanded) d.SetValueWithoutNotify((int)row.Get());
                    };
                    d.onValueChanged.AddListener(v => { if (!showing) Set(row, v); });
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
                    float v = (float)row.Get();
                    s.value = Steps(v);
                    says.text = row.Time ? v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s" : Logic.Percent(v);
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
                foreach (Row row in Rows) if (row.Entry != null) Put(row.Entry, row.Entry.DefaultValue); // the game's own have their page
                Put(Plugin.MenusOn, Plugin.MenusOn.DefaultValue);
                Kind.Again();
                Show();
                foreach (ConfigEntry<string> p in Plugin.Presets.Concat(Plugin.Icons)) p.Value = (string)p.DefaultValue;
                Put(Plugin.WheelAcross, Plugin.WheelAcross.DefaultValue); Put(Plugin.WheelUp, Plugin.WheelUp.DefaultValue);
                Extras.Reset();
                if (drawBinds != null) drawBinds();
            });
            Knob(on, "Position", delegate { Placer.Start(Object.FindFirstObjectByType<SettingsMenu>(), knob); });
            UsePresets(on);
            UseBinds(on);
            Turn(on, 0);
            Show();
        }
        private static int Steps(float v) { return Mathf.RoundToInt(v * 20f); }
        private static void Show()
        {
            showing = true;
            try { foreach (Action a in show.Values) a(); }
            finally { showing = false; }
        }
        // At once in the game, in the file when it has settled: a slider goes through many values.
        private static void Set(Row row, object to)
        {
            row.Put(to);
            if (row.Entry != null && (row.Entry == Plugin.Look || row.Entry == Plugin.Places)) Kind.Again();
            Show();
        }
        internal static void Put(ConfigEntryBase entry, object to)
        {
            ConfigFile file = entry.ConfigFile;
            bool each = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false;
            try { entry.BoxedValue = to; }
            finally { file.SaveOnConfigSet = each; }
            unsaved = Time.unscaledTime;
        }

        internal static void Tick()
        {
            if (unsaved >= 0f && (open == null || Time.unscaledTime > unsaved + 0.7f)) Save();
            if (open == null || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.3f;
            Show(); // which controller it is may have changed
            if (drawBinds != null && binds != null && binds.activeInHierarchy) drawBinds();
            if (again != null) again.text = Time.unscaledTime < sure ? "Press Again to Confirm" : Restore;
        }
        internal static void Save()
        {
            if (unsaved < 0f) return;
            unsaved = -1f;
            Plugin.Look.ConfigFile.Save();
            PlayerPrefs.Save();
        }
    }
}
