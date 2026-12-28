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
            internal bool Look;                         // for the one that goes through the kinds of controller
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
        internal static bool Placing { get { return open != null && Time.unscaledTime < placed + 2f; } } // the wheel shows where it goes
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
            if (page == null) Build(parts.MenuPrefab, after.gameObject);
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
        private static void Build(GameObject from, GameObject button)
        {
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
                Fill(a, "MAP AND TARGETING", left, title, bar, tick);
                Fill(b, "CONTROLLER SETTINGS", right, title, bar, tick);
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
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(360f, 40f);
                TMP_Text says = reset.GetComponentInChildren<TMP_Text>(true);
                says.text = Restore;
                says.textWrappingMode = TextWrappingModes.NoWrap;
                page = made;
            }
            finally { if (page == null) Object.Destroy(shelf); }
        }
        private const string Restore = "Restore Defaults";
        private static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject); }
        private static void Fill(Transform panel, string name, Row[] rows, Transform title, Transform bar, Transform tick)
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
                if (s != null) { s.onValueChanged = new Slider.SliderEvent(); s.gameObject.name = "Slider"; }
                Toggle t = g.GetComponentInChildren<Toggle>(true);
                if (t != null) { t.onValueChanged = new Toggle.ToggleEvent(); t.gameObject.name = "Toggle"; }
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
                Toggle c = t.GetComponentInChildren<Toggle>(true);
                if (c != null)
                {
                    show[row] = delegate { c.isOn = On(row.Entry); };
                    c.onValueChanged.AddListener(v => { if (!showing) Set(row, row.Entry is ConfigEntry<bool> ? (object)v : v ? NintendoButtons.SamePlaces : NintendoButtons.SameLetters); });
                    continue;
                }
                Text says = Part(t, "sliderLabel").GetComponent<Text>();
                says.horizontalOverflow = HorizontalWrapMode.Overflow;
                showing = true;
                s.wholeNumbers = true;
                s.minValue = row.Look ? 0 : Steps(row.Least);
                s.maxValue = row.Look ? Enum.GetValues(typeof(PadLook)).Length - 1 : Steps(row.Most);
                showing = false;
                show[row] = delegate
                {
                    s.value = row.Look ? (int)Plugin.Look.Value : Steps(((ConfigEntry<float>)row.Entry).Value);
                    says.text = row.Look ? Logic.Called(Plugin.Look.Value, Kind.Now) : row.Says(((ConfigEntry<float>)row.Entry).Value);
                };
                s.onValueChanged.AddListener(v => { if (!showing) Set(row, row.Look ? (object)(PadLook)(int)v : v / 20f); });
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
                foreach (ConfigEntry<string> p in Plugin.Presets) p.Value = (string)p.DefaultValue;
                placed = -9f;
            });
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
