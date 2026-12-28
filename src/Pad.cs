using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace GamepadOverhaul
{
    // The controller itself, read button by button whatever the game has bound to it.
    internal static class Pad
    {
        internal sealed class Key
        {
            internal readonly List<int> At = new List<int>(); // the buttons or triggers it is on
            internal Controls.Entry Entry;                    // set by the player in the controls screen
            internal string Name;                             // or always this one
            internal string Game;                             // or wherever the game has this
            internal bool Usual;                              // read by its usual name: there is no entry for it, or menus could not be left without it
            internal bool Held, Down, Up;
            internal void Read(Joystick from)
            {
                bool now = from != null && (Usual || (Entry == null && Game == null) ? At.Any(from.GetButtonById) : ReInput.players.GetPlayer(0).GetButton(Action));
                Down = now && !Held;
                Up = !now && Held;
                Held = now;
            }
            internal int Action { get { return Entry != null ? Entry.Id : ReInput.mapping.GetActionId(Game); } }
            internal bool Same(Key other) { return At.Any(other.At.Contains); }
        }
        private static Key Fixed(string name) { return new Key { Name = name }; }
        private static Key Theirs(string action) { return new Key { Game = action }; }
        private static Key Set(string name, string label, string button, string like, Pole way = Pole.Positive) { return new Key { Entry = Controls.Add(name, label, button, like, way) }; }

        // For going from one thing to the next in menus and panels.
        internal static readonly Key Left = Fixed("D-Pad Left"), Right = Fixed("D-Pad Right"), Above = Fixed("D-Pad Up"), Below = Fixed("D-Pad Down");
        // Wherever the player has put them in the game.
        internal static readonly Key Select = Theirs("Select"), Cancel = Theirs("Cancel"), Wheel = Theirs(Controls.Wheel);
        // This mod's own, in the order of the controls screen. Each starts on the button that has the game's action named last.
        // Main selects, on the map and in every menu, as the same button does in flight. Second sends units on the map.
        internal static readonly Key Main = Set("Select", "Select, press", "X", "Select"),
            B = Set("Back", "Back in menus", "B", "Cancel"),
            Filter = Set("Filter", "Filter wheel (hold)", "D-Pad Up", "Next Countermeasure"),
            Before = Set("Previous", "Map: previous unit", "D-Pad Left", Controls.Wheel),
            Next = Set("Next", "Map: next unit", "D-Pad Right", "Next Weapon"),
            ZoomIn = Set("ZoomIn", "Map: zoom in", "D-Pad Up", "Next Countermeasure"),
            ZoomOut = Set("ZoomOut", "Map: zoom out", "D-Pad Down", "Gear"),
            Second = Set("Orders", "Map: send units", "A", "Fire"),
            Panels = Set("Panels", "Map: side panels", "Right Stick Button", "Center"),
            Nozzle = Set("Nozzles", "Turn nozzles (hold)", "Right Stick Button", "Center"),
            Y = Set("Fly", "Aircraft: fly now", "Y", "Countermeasures"),
            LB = Set("PageBack", "Menus: jump back", "Left Shoulder", "Throttle", Pole.Negative),
            RB = Set("PageOn", "Menus: jump ahead", "Right Shoulder", "Throttle"),
            Details = Set("Details", "Menus: details, customize", "Right Stick Button", "Center"),
            MapFilter = Set("MapFilter", "Map: filter wheel (hold)", "D-Pad Up", "Next Countermeasure");
        private static readonly Key[] Ways = { Left, Right, Above, Below }, OnMap = { MapFilter, Before, Next, ZoomIn, ZoomOut, Panels, Main, Second }, InMenus = { B, Y, LB, RB, Details, Nozzle, Select, Cancel };
        private static readonly Key[] All = Ways.Concat(OnMap).Concat(InMenus).Concat(new[] { Filter, Wheel }).ToArray();
        internal static bool Known { get { return All.Length > 0; } } // the entries above exist once this class has been used
        internal static bool Stale;                                   // the controls have changed
        internal static Vector2 Move;
        private static int moveX = -1, moveY = -1;
        private static int stickX = -1, stickY = -1;
        internal static Joystick Stick;
        internal static Vector2 Look;
        private static float nextSearch;

        internal static float LastPress;
        internal static bool Ready { get { return Stick != null; } }
        // Used later than mouse and keyboard. Other things that Windows takes for a joystick, such as some keyboards, do not count.
        internal static bool LastUsed { get { return Stick != null && usedAt >= otherAt; } }
        private static float usedAt = -1f, otherAt, mouseWay;
        private static void WhoIsIt()
        {
            float now = Time.unscaledTime;
            if (Stick != null && (Stick.GetAnyButton() || Look.magnitude > 0.25f || Move.magnitude > 0.25f)) usedAt = now;
            Mouse m = ReInput.controllers.Mouse;
            Keyboard k = ReInput.controllers.Keyboard;
            mouseWay = Mathf.Max(0f, mouseWay - 60f * Time.unscaledDeltaTime);
            if (m != null) mouseWay += Mathf.Abs(m.GetAxisRaw(0)) + Mathf.Abs(m.GetAxisRaw(1));
            if (mouseWay > 25f || (m != null && m.GetAnyButtonDown()) || (k != null && k.GetAnyButtonDown())) { otherAt = now; mouseWay = 0f; }
        }

        internal static void Read()
        {
            if (!ReInput.isReady) { Stick = null; return; }
            if (Stick != null && !Stick.isConnected) { Stick = null; Plugin.Log.LogInfo("Controller gone"); }
            if (Stick == null && Time.unscaledTime >= nextSearch) { nextSearch = Time.unscaledTime + 1f; Search(); }
            Kind.Tick(Stick);
            if (Stale && Stick != null) Bindings();
            foreach (Key k in All) k.Read(Stick);
            Move = Stick == null || moveX < 0 || moveY < 0 ? Vector2.zero : new Vector2(Stick.GetAxisById(moveX), Stick.GetAxisById(moveY));
            if (Stick != null && Stick.GetAnyButtonDown()) LastPress = Time.unscaledTime;
            Look = Stick == null ? Vector2.zero : new Vector2(Stick.GetAxisById(stickX), Stick.GetAxisById(stickY));
            WhoIsIt();
        }

        private static readonly HashSet<string> told = new HashSet<string>();
        private static void Search()
        {
            foreach (Joystick j in ReInput.players.GetPlayer(0).controllers.Joysticks)
            {
                moveX = Find(j, "Left Stick X"); moveY = Find(j, "Left Stick Y");
                stickX = Find(j, "Right Stick X");
                stickY = Find(j, "Right Stick Y");
                bool whole = Ways.All(k => Find(j, k.Name) >= 0) && stickX >= 0 && stickY >= 0;
                if (told.Add(j.name)) Plugin.Log.LogInfo((whole ? "Controller: " : "Not a gamepad this mod can use: ") + j.name + ", with " + string.Join(", ", j.ElementIdentifiers.Select(e => e.name).ToArray()));
                if (!whole) continue;
                Stick = j;
                Bindings();
                return;
            }
        }

        private static int Find(Joystick j, string name)
        {
            foreach (ControllerElementIdentifier e in j.ElementIdentifiers) if (string.Equals(e.name, name.Trim(), StringComparison.OrdinalIgnoreCase)) return e.id;
            return -1;
        }

        // What each button does now, in the game and here.
        private static readonly Dictionary<int, List<string>> uses = new Dictionary<int, List<string>>();
        internal static bool WheelShares;
        internal static void Bindings()
        {
            Stale = false;
            pictures.Clear();
            uses.Clear();
            foreach (Key k in All) k.At.Clear();
            foreach (ControllerMap map in ReInput.players.GetPlayer(0).controllers.maps.GetAllMaps(ControllerType.Joystick))
            {
                if (map.controllerId != Stick.id || !map.enabled) continue;
                foreach (ActionElementMap m in map.AllMaps)
                {
                    InputAction act = ReInput.mapping.GetAction(m.actionId);
                    if (act == null) continue;
                    List<string> list;
                    if (!uses.TryGetValue(m.elementIdentifierId, out list)) uses[m.elementIdentifierId] = list = new List<string>();
                    list.Add(act.name);
                    foreach (Key k in All) if (k.Name == null && k.Action == m.actionId) k.At.Add(m.elementIdentifierId);
                }
            }
            foreach (Key k in All)
            {
                k.Usual = k.Entry != null && (!Controls.Ready || ((k == Main || k == B) && k.At.Count == 0));
                string name = k.Usual ? k.Entry.Button : k.Name;
                int id = name == null ? -1 : Find(Stick, name);
                if (id >= 0) k.At.Add(id);
            }
            WheelShares = Wheel.At.Any(e => uses[e].Any(a => a != Controls.Wheel && !Controls.Ours(a)));
        }
        // The game's own picture of a button, the ones its controls screen shows. Null if it has none for this pad.
        private static readonly Dictionary<int, Sprite> pictures = new Dictionary<int, Sprite>();
        internal static Sprite Picture(Key k) { return k.At.Count == 0 ? null : Picture(k.At[0]); }
        internal static Sprite LeftPicture { get { return Picture(Find("Left Stick", moveX)); } }
        internal static Sprite StickPicture { get { return Picture(Find("Right Stick", stickX)); } }
        internal static Sprite CrossPicture { get { return Picture(Find("D-Pad", -1)); } }
        private static int Find(string name, int otherwise) { int id = Stick == null ? -1 : Find(Stick, name); return id < 0 ? otherwise : id; }
        private static Sprite Picture(int id)
        {
            Sprite s;
            if (Stick == null || id < 0) return null;
            if (pictures.TryGetValue(id, out s) && s != null) return s;
            ControllerElementIdentifier e = Stick.GetElementIdentifierById(id);
            return pictures[id] = e == null ? null : e.GetGlyph(AxisRange.Full) as Sprite;
        }
        // What to call it on the screen.
        internal static string Label(Key k)
        {
            ControllerElementIdentifier e = Stick == null || k.At.Count == 0 ? null : Stick.GetElementIdentifierById(k.At[0]);
            return e == null ? "(no button)" : Logic.Short(Logic.Name(e.name, Kind.Now, Kind.Swapped));
        }

        // The game's own use of these buttons is put aside while the map has them. Only the answer to "is it pressed"
        // changes. Switching the bindings off instead would be saved with the player's controls.
        internal static readonly HashSet<string> Blocked = new HashSet<string>();
        private static readonly HashSet<Key> lingering = new HashSet<Key>();
        internal static void Block(bool map, bool panels)
        {
            Blocked.Clear();
            if (Stick == null) { lingering.Clear(); return; }
            bool menus = Menus.Showing;
            // While the filter wheel is open, a thumb that slips on the D-pad must not change the weapon or open the game's wheel.
            foreach (Key k in Ways) Hold(k, panels || menus || FilterWheel.Flying);
            Hold(Wheel, FilterWheel.Flying);
            // One of these is the trigger in flight. On the map and in menus they do something else, and must never do both.
            foreach (Key k in OnMap) Hold(k, map || panels || menus);
            Hold(Filter, panels || menus || FilterWheel.Waiting);
            foreach (Key k in InMenus) Hold(k, menus || (panels && (k == Select || k == Cancel)) || (Nozzles.Waiting && k == Nozzle) || (FilterWheel.Flying && k == Cancel));
            if (GameWheel.Waiting) foreach (int e in Wheel.At) foreach (string s in uses[e]) if (s != Controls.Wheel) Blocked.Add(s);
            if (map || panels) Blocked.Add("Fire"); // wherever it is: the game's own safety goes by a cursor, and there is none now
            if (map || panels || FilterWheel.Flying) { Add(stickX); Add(stickY); }
        }
        // A button still down from a menu stays blocked until it has been let go. The press that said "resume" would fire
        // a missile otherwise, and letting go of B would drop a target.
        private static void Hold(Key k, bool want)
        {
            if (want) lingering.Add(k);
            else if (!k.Held && !k.Up) lingering.Remove(k);
            if (lingering.Contains(k)) foreach (int e in k.At) Add(e);
        }
        private static void Add(int id)
        {
            List<string> list;
            if (uses.TryGetValue(id, out list)) foreach (string s in list) Blocked.Add(s);
        }

        internal static void Patch(Harmony h)
        {
            var bools = new HashSet<string> { "GetButton", "GetButtonDown", "GetButtonUp", "GetNegativeButtonDown", "GetButtonTimedPressDown", "GetButtonTimedPressUp" };
            var floats = new HashSet<string> { "GetAxis", "GetAxisRaw" };
            int n = 0;
            foreach (MethodInfo m in typeof(Player).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                ParameterInfo[] p = m.GetParameters();
                if (p.Length == 0 || p[0].ParameterType != typeof(string)) continue;
                if (bools.Contains(m.Name) && m.ReturnType == typeof(bool)) { h.Patch(m, new HarmonyMethod(typeof(Pad), m.Name == "GetButtonDown" ? "NoPressDown" : m.Name == "GetButtonUp" ? "NoPressUp" : m.Name == "GetButton" ? "NoPressHeld" : m.Name == "GetButtonTimedPressDown" ? "NoPressLong" : "NoPress")); n++; }
                else if (floats.Contains(m.Name) && m.ReturnType == typeof(float)) { h.Patch(m, new HarmonyMethod(typeof(Pad), "NoMove"), new HarmonyMethod(typeof(Pad), "Slower")); n++; }
            }
            if (n < 8) Plugin.Log.LogWarning("Only " + n + " of the controller questions found");
        }
        // A press that was held back until it was clear that it is only a tap. The game gets it now, once, whether it
        // acts on the press or on letting go.
        private static readonly HashSet<string> late = new HashSet<string>(), lateUp = new HashSet<string>();
        private static float lateUntil;
        // Says whether the game has anything there.
        internal static bool PassOn(Key k)
        {
            late.Clear(); lateUp.Clear();
            List<string> list;
            foreach (int e in k.At) if (uses.TryGetValue(e, out list)) foreach (string s in list) if (s != Controls.Wheel) { late.Add(s); lateUp.Add(s); }
            lateUntil = Time.unscaledTime + 0.1f;
            return late.Any(s => !Controls.Ours(s));
        }
        private static bool NoPressDown(string __0, ref bool __result) { return Late(late, __0, ref __result) && NoPress(__0, ref __result); }
        private static bool NoPressUp(string __0, ref bool __result) { return Late(lateUp, __0, ref __result) && NoPress(__0, ref __result); }
        private static bool Late(HashSet<string> from, string action, ref bool result)
        {
            if (from.Count == 0 || !from.Remove(action) || Time.unscaledTime > lateUntil) return true;
            result = true;
            return false;
        }
        private static bool NoPressLong(string __0, ref bool __result)
        {
            if (GameWheel.Shared && __0 == Controls.Wheel) { __result = GameWheel.Opens; return false; }
            return NoPress(__0, ref __result);
        }
        private static bool NoPressHeld(string __0, ref bool __result)
        {
            if (Nozzles.Held && __0 == "Axis Modifier") { __result = true; return false; }
            return NoPress(__0, ref __result);
        }
        private static bool NoPress(string __0, ref bool __result)
        {
            if (Blocked.Count == 0 || !Blocked.Contains(__0)) return true;
            __result = false;
            return false;
        }
        // The look slows down near a unit. Only the stick: a mouse is exact enough as it is.
        private static void Slower(string __0, ref float __result)
        {
            if (CockpitAim.Speed < 1f && (__0 == "Pan View" || __0 == "Tilt View")) __result *= CockpitAim.Speed;
        }
        private static bool NoMove(string __0, ref float __result)
        {
            if (Blocked.Count == 0 || !Blocked.Contains(__0)) return true;
            __result = 0f;
            return false;
        }
    }

    // Which hand has a screen that both the mouse and the gamepad can use: whichever was last on it.
    internal sealed class Hand
    {
        internal bool Mouse;
        private float way;
        private int since;
        internal void Start(bool mouse) { Mouse = mouse; way = 0f; since = Time.frameCount; }
        internal void Tick(bool pad)
        {
            Rewired.Mouse m = ReInput.controllers.Mouse;
            way = Mathf.Max(0f, way - 60f * Time.unscaledDeltaTime);
            if (m != null) way += Mathf.Abs(m.GetAxisRaw(0)) + Mathf.Abs(m.GetAxisRaw(1));
            if (!Mouse && Time.frameCount > since + 10 && (way > 25f || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) Mouse = true;
            else if (Mouse && pad) { Mouse = false; way = 0f; }
        }
    }
}
