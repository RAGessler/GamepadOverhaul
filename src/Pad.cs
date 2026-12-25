using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace CouchPilot
{
    // The controller itself, read button by button whatever the game has bound to it.
    internal static class Pad
    {
        internal sealed class Key
        {
            internal int Id = -1;
            internal bool Held, Down, Up;
            internal void Read(Joystick from)
            {
                bool now = from != null && Id >= 0 && from.GetButtonById(Id);
                Down = now && !Held;
                Up = !now && Held;
                Held = now;
            }
        }

        internal static readonly Key Left = new Key(), Right = new Key(), Above = new Key(), Below = new Key(), Panels = new Key(), Select = new Key(), Cancel = new Key();
        private static readonly Key[] All = { Left, Right, Above, Below, Panels, Select, Cancel };
        // For menus.
        // Main selects, on the map and in every menu, as the same button does in flight. Second sends units on the map.
        internal static readonly Key Main = new Key(), Second = new Key(), B = new Key(), Y = new Key(), LB = new Key(), RB = new Key();
        private static readonly Key[] Extra = { Main, Second, B, Y, LB, RB };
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
            foreach (Key k in All) k.Read(Stick);
            foreach (Key k in Extra) k.Read(Stick);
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
                Left.Id = Find(j, Plugin.FilterButton.Value);
                Right.Id = Find(j, "D-Pad Right");
                Above.Id = Find(j, "D-Pad Up");
                Below.Id = Find(j, "D-Pad Down");
                Panels.Id = Find(j, Plugin.PanelButton.Value);
                Main.Id = Find(j, Plugin.SelectButton.Value); Second.Id = Find(j, Plugin.OrderButton.Value); B.Id = Find(j, Plugin.BackButton.Value); Y.Id = Find(j, "Y");
                LB.Id = Find(j, "Left Shoulder"); RB.Id = Find(j, "Right Shoulder");
                moveX = Find(j, "Left Stick X"); moveY = Find(j, "Left Stick Y");
                stickX = Find(j, "Right Stick X");
                stickY = Find(j, "Right Stick Y");
                bool whole = Left.Id >= 0 && Right.Id >= 0 && Above.Id >= 0 && Below.Id >= 0 && Panels.Id >= 0 && stickX >= 0 && stickY >= 0;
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

        // What the game does with each button now. Select and Cancel are wherever the player has put them.
        private static readonly Dictionary<int, List<string>> uses = new Dictionary<int, List<string>>();
        internal static void Bindings()
        {
            uses.Clear();
            Select.Id = Cancel.Id = -1;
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
                    if (act.name == "Select") Select.Id = m.elementIdentifierId;
                    if (act.name == "Cancel") Cancel.Id = m.elementIdentifierId;
                }
            }
        }

        // The game's own use of these buttons is put aside while the map has them. Only the answer to "is it pressed"
        // changes. Switching the bindings off instead would be saved with the player's controls.
        internal static readonly HashSet<string> Blocked = new HashSet<string>();
        private static readonly HashSet<Key> lingering = new HashSet<Key>();
        internal static void Block(bool map, bool panels)
        {
            Blocked.Clear();
            if (Stick == null) { lingering.Clear(); return; }
            foreach (Key k in All)
                Hold(k, panels || Menus.Showing || (map && k != Select && k != Cancel) || (FilterWheel.Waiting && k == Above) || (Nozzles.Waiting && k == Panels) || (FilterWheel.Flying && k == Cancel));
            // One of these is the trigger in flight. On the map and in menus they do something else, and must never do both.
            foreach (Key k in Extra) Hold(k, Menus.Showing || ((map || panels) && (k == Main || k == Second)));
            if (map || panels) Blocked.Add("Fire"); // wherever it is: the game's own safety goes by a cursor, and there is none now
            if (map || panels || FilterWheel.Flying) { Add(stickX); Add(stickY); }
        }
        // A button still down from a menu stays blocked until it has been let go. The press that said "resume" would fire
        // a missile otherwise, and letting go of B would drop a target.
        private static void Hold(Key k, bool want)
        {
            if (want) lingering.Add(k);
            else if (!k.Held && !k.Up) lingering.Remove(k);
            if (lingering.Contains(k)) Add(k.Id);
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
                if (bools.Contains(m.Name) && m.ReturnType == typeof(bool)) { h.Patch(m, new HarmonyMethod(typeof(Pad), m.Name == "GetButtonDown" ? "NoPressDown" : m.Name == "GetButton" ? "NoPressHeld" : "NoPress")); n++; }
                else if (floats.Contains(m.Name) && m.ReturnType == typeof(float)) { h.Patch(m, new HarmonyMethod(typeof(Pad), "NoMove"), new HarmonyMethod(typeof(Pad), "Slower")); n++; }
            }
            if (n < 8) Plugin.Log.LogWarning("Only " + n + " of the controller questions found");
        }
        // A press that was held back until it was clear that it is only a tap. The game gets it now, once.
        private static readonly HashSet<string> late = new HashSet<string>();
        private static float lateUntil;
        internal static void PassOn(Key k)
        {
            late.Clear();
            List<string> list;
            if (uses.TryGetValue(k.Id, out list)) foreach (string s in list) late.Add(s);
            lateUntil = Time.unscaledTime + 0.1f;
        }
        private static bool NoPressDown(string __0, ref bool __result)
        {
            if (late.Count > 0 && late.Contains(__0))
            {
                late.Remove(__0);
                if (Time.unscaledTime <= lateUntil) { __result = true; return false; }
            }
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
