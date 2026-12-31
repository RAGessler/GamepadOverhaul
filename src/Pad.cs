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
            internal string Name, Other;                      // or always this one, by another name on some controllers
            internal bool Pull;                               // a trigger, which counts from half way
            internal string Game;                             // or wherever the game has this
            internal Func<bool> From;                         // one that the game does not know
            internal bool Usual;                              // read by its usual name: there is no entry for it, or menus could not be left without it
            internal bool Held, Down, Up;
            internal void Read(Joystick from)
            {
                bool now = from != null && (From != null ? From() : Pull ? At.Any(e => from.GetAxisById(e) > 0.5f) : Usual || (Entry == null && Game == null) ? At.Any(from.GetButtonById) : ReInput.players.GetPlayer(0).GetButton(Action));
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
        // Main targets on the map, as the same button does in flight. Second selects airfields and own units there, and sends them.
        internal static readonly Key Main = Set("Select", "Select, press", "X", "Select"),
            B = Set("Back", "Back in menus", "B", "Cancel"),
            Filter = Set("Filter", "Filter wheel (hold)", "D-Pad Up", "Next Countermeasure"),
            Before = Set("Previous", "Map: previous unit", "D-Pad Left", Controls.Wheel),
            Next = Set("Next", "Map: next unit", "D-Pad Right", "Next Weapon"),
            ZoomIn = Set("ZoomIn", "Map: zoom in", "D-Pad Up", "Next Countermeasure"),
            ZoomOut = Set("ZoomOut", "Map: zoom out", "D-Pad Down", "Gear"),
            Second = Set("Orders", "Map: select, send units", "A", "Fire"),
            Panels = Set("Panels", "Map: side panels", "Right Stick Button", "Center"),
            Nozzle = Set("Nozzles", "Turn nozzles (hold)", "Right Stick Button", "Center"),
            Y = Set("Fly", "Aircraft: fly now", "Y", "Countermeasures"),
            LB = Set("PageBack", "Menus: jump back", "Left Shoulder", "Throttle", Pole.Negative),
            RB = Set("PageOn", "Menus: jump ahead", "Right Shoulder", "Throttle"),
            Details = Set("Details", "Menus: details, customize", "Right Stick Button", "Center"),
            MapFilter = Set("MapFilter", "Map: filter wheel (hold)", "D-Pad Up", "Next Countermeasure");
        // What presses things and leads back in menus and panels, as on each controller in other games: A and B, Cross and
        // Circle, and on a Nintendo pad A on the right and B below. On no button if the player wants Main and B there, or has moved them.
        private static readonly Key Yes = Fixed("Yes"), No = Fixed("No");
        internal static Key Accept { get { return Yes.At.Count > 0 ? Yes : Main; } }
        internal static Key Back { get { return No.At.Count > 0 ? No : B; } }
        private static readonly Key[] Ways = { Left, Right, Above, Below }, OnMap = { MapFilter, Before, Next, ZoomIn, ZoomOut, Panels, Main, Second }, InMenus = { Yes, No, B, Y, LB, RB, Details, Nozzle, Select, Cancel };
        private static readonly Key[] All = Ways.Concat(OnMap).Concat(InMenus).Concat(new[] { Filter, Wheel }).Concat(Extras.Spots.Select(s => s.Key)).ToArray();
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
            // The buttons have changed places under a thumb that is still down. That press has done its work, and is no other one now.
            if (Stick == null) settling = false;
            else if (settling)
            {
                foreach (Key k in All) k.Down = k.Up = false;
                if (Time.unscaledTime > settleFrom + 0.1f && !Stick.GetAnyButton()) settling = false;
            }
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

        private static int Find(Joystick j, string name, string other) { int id = Find(j, name); return id < 0 ? Find(j, other) : id; }
        private static bool settling, crossed;
        private static int yes0, no0;
        private static float settleFrom;
        private static bool On(Key k, int id) { return k.At.Count == 1 && k.At[0] == id; }

        // What each button does now, in the game and here.
        private static readonly Dictionary<int, List<string>> uses = new Dictionary<int, List<string>>();
        internal static bool WheelShares;
        // How long a button has to be down for a hold: the game's own Button Hold Delay, everywhere.
        internal static float HoldTime { get { return Mathf.Max(0.05f, PlayerSettings.pressDelay); } }
        private static readonly List<string> nothing = new List<string>();
        internal static List<string> Uses(int element) { List<string> list; return uses.TryGetValue(element, out list) ? list : nothing; }
        // The stick the game's wheels are pointed with, by the player's controls.
        private static int Points;
        internal static Vector2? Pointer { get { return Points == 1 ? Look : Points == 2 ? Move : (Vector2?)null; } }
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
                int id = name == null ? -1 : k.Other == null ? Find(Stick, name) : Find(Stick, name, k.Other);
                if (id >= 0) k.At.Add(id);
            }
            // Only while Main and B are where they usually are: whoever has moved them gets them there in menus too.
            // And never on a button that menus use for something else.
            int low = Find(Stick, "A", "Cross"), side = Find(Stick, "B", "Circle"), left = Find(Stick, "X", "Square");
            if (Plugin.AcceptWithA.Value && low >= 0 && side >= 0 && On(Main, left) && On(B, side) && !new[] { Y, LB, RB, Details }.Any(k => k.At.Contains(low) || k.At.Contains(side)))
            {
                // A Nintendo pad in Xbox places: the right button, marked A, is heard as B.
                Yes.At.Add(Kind.Swapped ? side : low);
                No.At.Add(Kind.Swapped ? low : side);
            }
            if (crossed != Kind.Swapped || yes0 != Accept.At.FirstOrDefault() || no0 != Back.At.FirstOrDefault()) { settling = true; settleFrom = Time.unscaledTime; }
            crossed = Kind.Swapped; yes0 = Accept.At.FirstOrDefault(); no0 = Back.At.FirstOrDefault();
            Extras.Sort();
            List<string> look, fly;
            const string point = "Radial Menu Horizontal";
            Points = uses.TryGetValue(stickX, out look) && look.Contains(point) ? 1 : uses.TryGetValue(moveX, out fly) && fly.Contains(point) ? 2 : 0;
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
            foreach (Key k in InMenus) Hold(k, menus || (panels && (k == Select || k == Cancel || k == Yes || k == No)) || (map && MapPad.Picks && k == Yes) || (Nozzles.Waiting && k == Nozzle) || ((FilterWheel.Flying || GameWheel.Keeps) && k == Cancel));
            foreach (Extras.Spot s in Extras.Spots) { if (s.Through) lingering.Remove(s.Key); Hold(s.Key, Extras.Hides(s), s.Through); }
            if (GameWheel.Waiting) foreach (int e in Wheel.At) foreach (string s in uses[e]) if (s != Controls.Wheel) Blocked.Add(s);
            // Wherever it is: the game's own Weapon Safety Lock goes by a cursor, and there is none now. Not if the player has that off.
            if ((map || panels) && PlayerSettings.menuWeaponSafety) Blocked.Add("Fire");
            if (map || panels || FilterWheel.Flying) { Add(stickX); Add(stickY); }
        }
        // A button still down from a menu stays blocked until it has been let go. The press that said "resume" would fire
        // a missile otherwise, and letting go of B would drop a target.
        private static void Hold(Key k, bool want, bool free = false)
        {
            if (free) return;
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
            MethodInfo before = AccessTools.Method(typeof(Player), "GetAxisRawPrev", new[] { typeof(string) });
            if (before != null) h.Patch(before, new HarmonyMethod(typeof(Pad), "MoveBefore"));
            if (n < 8) Plugin.Log.LogWarning("Only " + n + " of the controller questions found");
        }
        // A press the game has not had from the button itself: one that was held back until it was clear that it is only a
        // tap, or one from another button. It gets it once, whether it acts on the press, on letting go or on holding.
        // All that ask in the same frame get the same answer.
        private sealed class Gift { internal float Until, Since; internal int Frame = -1; internal bool Stays; }
        private static readonly Dictionary<string, Gift> downs = new Dictionary<string, Gift>(), ups = new Dictionary<string, Gift>(), longs = new Dictionary<string, Gift>();
        internal static readonly HashSet<string> Given = new HashSet<string>(); // held down from another button
        internal static void Give(string action) { downs[action] = Short(); ups[action] = Short(); }
        internal static void GiveLong(string action) { downs[action] = Short(); longs[action] = Short(); }
        private static Gift Short() { return new Gift { Until = Time.unscaledTime + 0.1f, Since = float.NegativeInfinity }; }
        // A press that began a while ago and goes on: the game is told how long it has been held.
        internal static void Late(List<string> actions, float since)
        {
            foreach (string s in actions) { downs[s] = Short(); longs[s] = new Gift { Until = float.PositiveInfinity, Since = since, Stays = true }; }
        }
        internal static void Forget(List<string> actions) { foreach (string s in actions) longs.Remove(s); }
        // Says whether the game has anything there.
        internal static bool PassOn(Key k)
        {
            bool any = false;
            foreach (int e in k.At) foreach (string s in Uses(e)) if (s != Controls.Wheel) { Give(s); any |= !Controls.Ours(s); }
            return any;
        }
        private static bool Got(Dictionary<string, Gift> from, string action, float held)
        {
            Gift g;
            if (from.Count == 0 || !from.TryGetValue(action, out g)) return false;
            if (Time.unscaledTime > g.Until || (g.Frame >= 0 && g.Frame != Time.frameCount)) { from.Remove(action); return false; }
            if (Time.unscaledTime - g.Since < held) return false;
            g.Frame = Time.frameCount;
            return true;
        }
        private static bool NoPressDown(string __0, ref bool __result) { return (__result = Got(downs, __0, 0f)) ? false : NoPress(__0, ref __result); }
        private static bool NoPressUp(string __0, ref bool __result) { return (__result = Got(ups, __0, 0f)) ? false : NoPress(__0, ref __result); }
        private static bool NoPressLong(string __0, float __1, ref bool __result)
        {
            Gift g;
            if (longs.Count > 0 && longs.TryGetValue(__0, out g) && g.Stays)
            {
                // Once, from here only: the button itself would say it a second time.
                if (g.Frame < 0 && Time.unscaledTime - g.Since >= __1) g.Frame = Time.frameCount;
                __result = g.Frame == Time.frameCount;
                return false;
            }
            if (Got(longs, __0, __1)) { __result = true; return false; }
            if (GameWheel.Shared && __0 == Controls.Wheel) { __result = GameWheel.Opens; return false; }
            return NoPress(__0, ref __result);
        }
        private static bool NoPressHeld(string __0, ref bool __result)
        {
            if ((Nozzles.Held && __0 == "Axis Modifier") || (Given.Count > 0 && Given.Contains(__0))) { __result = true; return false; }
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
        // An axis pushed by a button that is not on it. The game also asks where it was the frame before.
        private sealed class Thrust { internal float Much; internal int From, To = int.MaxValue; }
        private static readonly Dictionary<string, Thrust> pushed = new Dictionary<string, Thrust>();
        internal static void Push(string axis, float much) { pushed[axis] = new Thrust { Much = much, From = Time.frameCount }; }
        internal static void Release(string axis) { Thrust t; if (pushed.TryGetValue(axis, out t)) t.To = Time.frameCount; }
        private static bool MoveBefore(string __0, ref float __result)
        {
            Thrust t;
            if (pushed.Count == 0 || !pushed.TryGetValue(__0, out t) || Time.frameCount <= t.From || Time.frameCount > t.To) return true;
            __result = t.Much;
            return false;
        }
        private static bool NoMove(string __0, ref float __result)
        {
            Thrust t;
            if (pushed.Count > 0 && pushed.TryGetValue(__0, out t) && Time.frameCount < t.To) { __result = t.Much; return false; }
            if (GameWheel.Deaf && (__0 == "Radial Menu Horizontal" || __0 == "Radial Menu Vertical")) { __result = 0f; return false; }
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
