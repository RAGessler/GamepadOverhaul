using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // The screen on which the filter wheel is put in its place: nothing but the HUD and the wheel. In flight it is the
    // player's own HUD. Without an aircraft there is none, so one is drawn, with everything where the game has it.
    internal static class Placer
    {
        internal static bool On;
        private static SettingsMenu host;
        private static readonly List<Canvas> hidden = new List<Canvas>();
        private static bool hudWas, ofGame;
        private static GameObject screen;
        private static Vector2 at, grip;               // from the middle, in the units of the canvas
        private static bool known, dragging;
        private static readonly Repeat l = new Repeat(), r = new Repeat(), u = new Repeat(), d = new Repeat();

        private static GameObject HudCanvas { get { FlightHud h = SceneSingleton<FlightHud>.i; return h == null ? null : ((Canvas)HarmonyLib.AccessTools.Field(typeof(FlightHud), "canvas").GetValue(h)).gameObject; } }

        internal static void Start(SettingsMenu from, GameObject button)
        {
            if (On || from == null) return;
            host = from; On = true; known = dragging = false;
            GameObject hud = HudCanvas;
            ofGame = hud != null && Units.Plane != null;
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.enabled && from.transform.IsChildOf(c.transform)) { c.enabled = false; hidden.Add(c); }
            if (ofGame) { hudWas = hud.activeSelf; FlightHud.EnableCanvas(true); }
            Build(button);
        }
        internal static void Stop()
        {
            if (!On) return;
            On = false;
            foreach (Canvas c in hidden) if (c != null) c.enabled = true;
            hidden.Clear();
            // Unless the mission goes on already, which has seen to it itself.
            if (ofGame && host != null && HudCanvas != null) FlightHud.EnableCanvas(hudWas);
            Object.Destroy(screen);
        }

        internal static string Says { get { return Logic.Side(Plugin.WheelAcross.Value, "Left", "Right") + "\n" + Logic.Side(Plugin.WheelUp.Value, "Down", "Up"); } }
        internal static List<Hint> Hints()
        {
            return new List<Hint> { new Hint("Move", Pad.LeftPicture, "L-STICK"), new Hint("Fine", Pad.CrossPicture, "D-PAD"), new Hint("Reset", Pad.Y), new Hint("Back", Pad.Back) };
        }

        // Each frame, whoever is moving it.
        internal static void Tick()
        {
            if (!On) return;
            if (host == null || !host.gameObject.activeInHierarchy) { Stop(); return; } // the settings were closed some other way
            Vector2 edge = Screens.Edge;
            if (edge == Vector2.zero) return;           // nothing drawn yet
            if (!known) { at = new Vector2(Logic.Across(Plugin.WheelAcross.Value, edge.x), Plugin.WheelUp.Value * edge.y); known = true; }
            if (Menus.Active) { dragging = false; return; }
            Vector2 mouse = ((Vector2)Input.mousePosition - new Vector2(Screen.width, Screen.height) / 2f) * 1080f / Screen.height;
            if (Input.GetMouseButtonDown(0) && (mouse - at).magnitude < Screens.Radius) { dragging = true; grip = at - mouse; }
            if (!Input.GetMouseButton(0)) dragging = false;
            if (dragging) To(mouse + grip);
        }
        // The same on the gamepad, called by the menus in the place of their own frame.
        internal static void ByPad()
        {
            if (Pad.Back.Down) { Stop(); return; }
            if (Pad.Y.Down) { Reset(); return; }
            if (!known) return;
            float x = Pad.Move.x, y = Pad.Move.y, now = Time.unscaledTime;
            Logic.Curve(ref x, ref y, 0.15f);
            Vector2 by = new Vector2(x, y) * 900f * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (l.Fires(Pad.Left.Down, Pad.Left.Held, now)) by.x -= 4f;
            if (r.Fires(Pad.Right.Down, Pad.Right.Held, now)) by.x += 4f;
            if (u.Fires(Pad.Above.Down, Pad.Above.Held, now)) by.y += 4f;
            if (d.Fires(Pad.Below.Down, Pad.Below.Held, now)) by.y -= 4f;
            if (by != Vector2.zero) To(at + by);
        }
        private static void To(Vector2 p)
        {
            Vector2 edge = Screens.Edge;
            at = new Vector2(Mathf.Clamp(p.x, -edge.x, edge.x), Mathf.Clamp(p.y, -edge.y, edge.y));
            Page.Put(Plugin.WheelAcross, Mathf.Clamp(Logic.Share(at.x, edge.x), -1f, 1f));
            Page.Put(Plugin.WheelUp, edge.y <= 0f ? 0f : at.y / edge.y);
        }
        private static void Reset()
        {
            Page.Put(Plugin.WheelAcross, Plugin.WheelAcross.DefaultValue);
            Page.Put(Plugin.WheelUp, Plugin.WheelUp.DefaultValue);
            known = dragging = false;
        }

        // ---- what is on the screen ----

        private static void Build(GameObject button)
        {
            screen = new GameObject("GamepadOverhaulPlacer", typeof(RectTransform));
            Canvas c = screen.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 490;                       // the wheel and the hints are in front of it
            CanvasScaler s = screen.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 1f;
            screen.AddComponent<GraphicRaycaster>();
            if (!ofGame)
            {
                Image sky = Screens.Picture(screen.transform, Color.white);
                sky.sprite = Sky(); sky.raycastTarget = true;
                sky.rectTransform.anchorMin = Vector2.zero; sky.rectTransform.anchorMax = Vector2.one; sky.rectTransform.sizeDelta = Vector2.zero;
                Hud();
            }
            Word("FILTER WHEEL POSITION", 0f, 490f, 26f, 0.5f, Color.white);
            if (!ofGame) Word("Example HUD. Open this in flight to see your own.", 0f, 456f, 19f, 0.5f, new Color(0.8f, 0.8f, 0.8f));
            Page.Knob(Page.Press(button, screen.transform, "Placer back", "< Back to Gamepad Settings", 0f, 0f, 360f, 42f), -190f, Stop);
            Page.Knob(Page.Press(button, screen.transform, "Placer reset", "Reset Wheel Position", 0f, 0f, 360f, 42f), 190f, Reset);
        }

        private static Sprite sky;
        private static Sprite Sky()
        {
            if (sky != null) return sky;
            Texture2D t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 64; y++) t.SetPixel(0, y, Color.Lerp(new Color(0.30f, 0.38f, 0.46f), new Color(0.05f, 0.10f, 0.20f), y / 63f));
            t.Apply();
            return sky = Sprite.Create(t, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f));
        }

        private static Color ink;
        private static Vector2 corner;                  // what the places are counted from: the middle, or a corner of the screen
        private static TextMeshProUGUI Word(string says, float x, float y, float size, float side, Color c)
        {
            TextMeshProUGUI t = Screens.Dial.Word(screen.transform, size, 600f);
            t.enableAutoSizing = false; t.fontSize = size; t.text = says; t.color = c;
            t.alignment = side == 0f ? TextAlignmentOptions.Left : side == 1f ? TextAlignmentOptions.Right : TextAlignmentOptions.Center;
            t.rectTransform.pivot = new Vector2(side, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            return t;
        }
        // The places below are those of a picture of the game 2560 wide and 1440 high, from its upper left corner.
        private static Vector2 P(float x, float y) { return new Vector2(x - 2560f * corner.x, 1440f * (1f - corner.y) - y) * 0.75f; }
        private static void Line(float x1, float y1, float x2, float y2, float wide = 2f, Color? c = null)
        {
            Vector2 a = P(x1, y1), b = P(x2, y2);
            Image i = Screens.Picture(screen.transform, c ?? ink);
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = corner;
            i.rectTransform.sizeDelta = new Vector2((b - a).magnitude + Mathf.Min(wide * 0.4f, 1.5f), wide * 0.75f);
            i.rectTransform.anchoredPosition = (a + b) / 2f;
            i.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        }
        private static void Lines(params float[] p) { for (int i = 0; i + 3 < p.Length; i += 2) Line(p[i], p[i + 1], p[i + 2], p[i + 3]); }
        private static void Say(string says, float x, float y, float side = 0.5f, float size = 21f) { Vector2 p = P(x, y); RectTransform t = Word(says, p.x, p.y, size, side, ink).rectTransform; t.anchorMin = t.anchorMax = corner; t.anchoredPosition = p; }

        private static void Hud()
        {
            ink = NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.AllClear;
            corner = new Vector2(0.5f, 0.5f);
            // Heading.
            for (int i = 0; i < 30; i++)
            {
                float x = 963f + i * 21.62f;
                bool big = i % 10 == 7;
                Line(x, big ? 291f : 297f, x, big ? 316f : 311f, big ? 3f : 2f);
                if (i % 2 == 1) Say((9 + i * 3).ToString("000"), x, big ? 273f : 278f, 0.5f, big ? 21f : 12f);
            }
            Lines(1273f, 344f, 1287f, 344f, 1280f, 331f, 1273f, 344f);
            Say("53°", 1280f, 379f);
            // Pitch.
            foreach (int way in new[] { -1, 1 })
            {
                foreach (float[] step in new[] { new[] { 535f, 10f }, new[] { 646f, 5f }, new[] { 867f, -5f } })
                {
                    float y = step[0], end = step[1] < 0f ? y - 16f : y + 16f;
                    Lines(1280f + way * 174f, y, 1280f + way * 101f, y, 1280f + way * 101f, end);
                    Say(step[1].ToString("0"), 1280f + way * 193f, y, 0.5f, 17f);
                }
                Lines(1280f + way * 192f, 773f, 1280f + way * 192f, 757f, 1280f + way * 31f, 757f);
                Line(1280f + way * 8f, 754f, 1280f + way * 16f, 754f);
                Line(1280f + way * 6f, 719f, 1280f + way * 32f, 719f);
            }
            Line(1280f, 688f, 1280f, 745f);
            for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, b = a + Mathf.PI / 6f; Line(1280f + 8f * Mathf.Cos(a), 754f + 8f * Mathf.Sin(a), 1280f + 8f * Mathf.Cos(b), 754f + 8f * Mathf.Sin(b)); }
            // Speed and height.
            Say("854km/h", 1002f, 688f, 1f); Say("1.6°", 1010f, 719f, 1f); Say("α", 901f, 719f, 0f); Say("M", 901f, 750f, 0f); Say("0.73", 1002f, 750f, 1f); Say("G", 901f, 781f, 0f); Say("1.0", 1002f, 781f, 1f); Say("[1.3]", 1002f, 812f, 1f);
            Say("+0.5m/s", 1574f, 688f, 0f); Say("2998m", 1574f, 719f, 0f); Say("R[2723m]", 1574f, 754f, 0f);
            // Fuel on the left, throttle on the right.
            foreach (int way in new[] { -1, 1 })
            {
                for (int i = 0; i < 16; i++)
                {
                    float y1 = 580f + i * 17.5f, y2 = y1 + 17.5f;
                    Line(1280f + way * Bow(y1), y1, 1280f + way * Bow(y2), y2);
                    if (y1 > 640f) Line(1280f + way * (Bow(y1) - 9f), y1, 1280f + way * (Bow(y2) - 9f), y2, 8f);
                }
                foreach (float y in new[] { 580f, 860f }) Line(1280f + way * Bow(y), y, 1280f + way * (Bow(y) - 16f), y + (y < 720f ? 3f : -3f));
                float tip = way < 0 ? 630f : 664f;
                Lines(1280f + way * 486f, tip, 1280f + way * 497f, tip, 1280f + way * 510f, tip + 17f, 1280f + way * 572f, tip + 17f);
                Say(way < 0 ? "80%" : "79%", 1280f + way * 537f, tip, 0.5f);
            }
            Say("FUEL", 816f, 882f); Say("THROTTLE", 1743f, 882f);
            // Countermeasures and weapon.
            for (int i = 0; i < 12; i++) { float x = 919f + i % 4 * 21.5f, y = 891f + i / 4 * 21.5f; Lines(x, y, x + 17f, y, x + 17f, y + 17f, x, y + 17f, x, y); }
            Say("FLARE", 1002f, 982f, 1f); Say("72", 1002f, 1013f, 1f);
            Lines(1574f, 921f, 1645f, 921f); Lines(1645f, 916f, 1694f, 916f, 1694f, 928f, 1645f, 928f, 1645f, 916f);
            Say("GUN 27MM", 1574f, 982f, 0f); Say("540", 1574f, 1013f, 0f);
            // The small map and the state of the aircraft keep to the corners on any screen.
            corner = Vector2.zero;
            Line(0f, 1228f, 440f, 1228f, 424f, new Color(0.1f, 0.12f, 0.12f, 0.6f));
            Color full = ink;
            ink = new Color(ink.r, ink.g, ink.b, 0.35f);
            for (int i = 1; i < 6; i++) { Line(i * 73f, 1017f, i * 73f, 1440f, 1.5f); Line(0f, 1017f + i * 70f, 440f, 1017f + i * 70f, 1.5f); }
            ink = Color.white; Lines(213f, 1330f, 224f, 1356f, 202f, 1356f, 213f, 1330f);
            ink = full; Say("Hb93", 380f, 1400f, 0.5f, 14f);
            corner = new Vector2(1f, 0f);
            ink = new Color(ink.r, ink.g, ink.b, 0.6f);
            Lines(2425f, 1160f, 2410f, 1245f, 2408f, 1290f, 2330f, 1325f, 2330f, 1340f, 2400f, 1350f, 2362f, 1395f, 2362f, 1415f, 2425f, 1405f, 2488f, 1415f, 2488f, 1395f, 2450f, 1350f, 2520f, 1340f, 2520f, 1325f, 2442f, 1290f, 2440f, 1245f, 2425f, 1160f);
        }
        // How far out the bent gauges are at a height: 487 in the middle and 469 at their ends.
        private static float Bow(float y) { float t = (y - 720f) / 140f; return 487f - 18f * t * t; }
    }
}
