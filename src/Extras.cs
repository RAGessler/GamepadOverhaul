using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Rewired;
using UnityEngine;

namespace GamepadOverhaul
{
    // A double tap and a hold for every button, on top of what it does in the game. Only in flight. What they can do is what
    // the game has in its own controls screen or on its filter buttons, and this mod's filter wheel: nothing new, only more room for it on a gamepad.
    internal static class Extras
    {
        // Press: as a short press. While: as long as the button is down. Long: what the game does when it is held. Opens: a wheel, there until the button is let go.
        // Button: one of the game's filter buttons, clicked. Slice: a filter of the wheel, and off again.
        // More, Less: an axis pushed all the way while the button is down.
        internal enum How { Press, While, Long, Opens, Filter, Flip, Button, Slice, More, Less }
        internal sealed class Act
        {
            internal string Id, Action, Label;           // Id: as it is written in the file
            internal How How;
            internal string Button;                      // the game's filter button
            internal int Place = -1;                     // the setting of the wheel's filter, which the player can rename or take away
            internal string Says { get { return Place >= 0 ? "Filter Wheel: " + (Filters.At(Place) == null ? "None" : Filters.At(Place).Name) : Label ?? Called(Action); } }
            // Only the filters on the wheel are offered: the nineteen buttons one by one made the list too long. One that is bound already stays.
            internal bool There { get { return Button != null ? Spots.Any(s => s.Has(Id)) : Place < 0 || Filters.At(Place) != null; } }
        }
        private static Act A(How how, string action, string id = null, string label = null) { return new Act { How = how, Action = action, Id = id ?? action, Label = label }; }
        private static IEnumerable<Act> OfFilters()
        {
            for (int i = 0; i < Filters.Places; i++) yield return new Act { How = How.Slice, Id = "Filter Slice " + (i + 2), Place = i };
            foreach (string b in Logic.Sides.Concat(Logic.Types).Concat(Logic.Kinds).Concat(new[] { Logic.Laser, Logic.Hud }))
                yield return new Act { How = How.Button, Id = "Filter " + b, Button = b, Label = "Target Filter: " + Filters.Called(b) };
        }
        private static readonly Act[] all = new[]
        {
            A(How.Press, "Gear"), A(How.Press, "Radar"), A(How.Press, "Night Vis"), A(How.Press, "Nav Lights"), A(How.Press, "Toggle Engine"),
            A(How.Press, "Flight Assist"), A(How.Long, "Flight Assist", "Auto Hover", "Auto Hover"), A(How.More, "Throttle", "Throttle Up", "Throttle Up"), A(How.Less, "Throttle", "Throttle Down", "Throttle Down"), A(How.While, "Brake"), A(How.While, "Axis Modifier"),
            A(How.More, "Custom Axis 1", "Custom Axis 1 Up", "Custom Axis 1 Up"), A(How.Less, "Custom Axis 1", "Custom Axis 1 Down", "Custom Axis 1 Down"),
            A(How.Press, "Next Weapon"), A(How.Press, "Previous Weapon"), A(How.Press, "Link Guns"), A(How.Press, "Turret Control"),
            A(How.While, "Countermeasures"), A(How.Press, "Next Countermeasure"),
            A(How.Press, "Select"), A(How.Long, "Select", "Select All", "Select Targets in View"), A(How.Press, "Cancel"), A(How.Long, "Cancel", "Deselect All", "Deselect All Targets"),
            A(How.Press, "Center"), A(How.While, "Free Look"), A(How.Press, "Switch View"), A(How.Long, "Switch View", "Camera Menu", "Camera Menu"), A(How.Press, "Map"),
            A(How.More, "Zoom View", "Zoom In", "Zoom In"), A(How.Less, "Zoom View", "Zoom Out", "Zoom Out"), A(How.More, "FOV", "FOV Narrower", "Narrower Field of View"), A(How.Less, "FOV", "FOV Wider", "Wider Field of View"),
            A(How.While, "Cycle Look At"), A(How.While, "Spectate Next Aircraft"), A(How.Press, "Change Spectate Faction"),
            A(How.Opens, Controls.Wheel), A(How.Opens, "Weapon Wheel"), A(How.Filter, null, "Filter Wheel", "Filter Wheel"), A(How.Flip, null, "Toggle Filter", "Toggle Target Filter")
        }.Concat(OfFilters()).Concat(new[]
        {
            A(How.Press, "Slow Motion"), A(How.Press, "VoteKickYes"), A(How.Press, "VoteKickNo"), A(How.Press, "TacviewToggleRecording"), A(How.Press, "Eject")
        }).ToArray();
        // Those that this version of the game has.
        internal static Act[] Acts { get { return ReInput.isReady ? all.Where(a => a.Action == null ? a.There : ReInput.mapping.GetActionId(a.Action) >= 0).ToArray() : all; } }
        internal static Act Find(string id) { return string.IsNullOrEmpty(id) ? null : all.FirstOrDefault(a => string.Equals(a.Id, id.Trim(), StringComparison.OrdinalIgnoreCase) && a.There); }
        // As the game's controls screen calls it.
        internal static string Called(string action)
        {
            InputAction a = ReInput.isReady ? ReInput.mapping.GetAction(action) : null;
            return a == null || string.IsNullOrEmpty(a.descriptiveName) ? action : a.descriptiveName;
        }

        internal sealed class Spot
        {
            internal string Name, Title;                 // in the file, and on the screen
            internal Pad.Key Key;
            internal ConfigEntry<string> Once, Twice, Long; // Once: only where the game has nothing
            internal bool Free { get { return Key.From != null; } }
            internal readonly Taps Taps = new Taps();
            // It fires or pauses, and what does is this. Nothing may wait for a second tap there.
            internal string Kept;
            internal bool Never { get { return Kept != null; } }
            internal bool AtOnce;                        // it acts for as long as it is down, so it cannot wait either and has no hold to give
            internal bool Through;                       // held longer than a tap, and that is the game's
            internal Act Going;
            internal bool Brief;                         // for one frame only
            internal Act OnTwice { get { return Never ? null : Find(Twice.Value); } }
            internal Act OnLong { get { return Never || AtOnce ? null : Find(Long.Value); } }
            internal Act OnOnce { get { return Free ? Find(Once.Value) : null; } }
            internal bool Has(string id) { return new[] { Once, Twice, Long }.Any(e => e != null && string.Equals(e.Value.Trim(), id, StringComparison.OrdinalIgnoreCase)); }
            internal bool Used { get { return OnTwice != null || OnLong != null || OnOnce != null; } }
        }
        private static Spot S(string name, string title, string on, string other = null, bool pull = false) { return new Spot { Name = name, Title = title, Key = new Pad.Key { Name = on, Other = other, Pull = pull } }; }
        internal static readonly Spot[] Spots =
        {
            S("DPadUp", "D-Pad Up", "D-Pad Up"), S("DPadDown", "D-Pad Down", "D-Pad Down"), S("DPadLeft", "D-Pad Left", "D-Pad Left"), S("DPadRight", "D-Pad Right", "D-Pad Right"),
            S("A", "A", "A", "Cross"), S("B", "B", "B", "Circle"), S("X", "X", "X", "Square"), S("Y", "Y", "Y", "Triangle"),
            S("LeftShoulder", "Left Shoulder", "Left Shoulder", "L1"), S("RightShoulder", "Right Shoulder", "Right Shoulder", "R1"),
            S("LeftTrigger", "Left Trigger", "Left Trigger", "L2", true), S("RightTrigger", "Right Trigger", "Right Trigger", "R2", true),
            S("LeftStick", "Left Stick Button", "Left Stick Button", "L3"), S("RightStick", "Right Stick Button", "Right Stick Button", "R3"),
            S("Back", "Back", "Back", "Create"),
            new Spot { Name = "TouchpadLeft", Title = "Touchpad Left", Key = new Pad.Key { Name = "Touchpad Left", From = () => Touchpad.Left } },
            new Spot { Name = "TouchpadCenter", Title = "Touchpad Center", Key = new Pad.Key { Name = "Touchpad Center", From = () => Touchpad.Middle } },
            new Spot { Name = "TouchpadRight", Title = "Touchpad Right", Key = new Pad.Key { Name = "Touchpad Right", From = () => Touchpad.Right } }
        };

        internal static void Bind(ConfigFile file)
        {
            string can = "Empty: as it is without this. Or one of: " + string.Join(", ", all.Where(a => a.Button == null).Select(a => a.Id).ToArray()) + ".";
            foreach (Spot s in Spots)
            {
                if (s.Free) s.Once = file.Bind("Extra binds", s.Name + "Tap", "", "What pressing this part of the touchpad does in flight, on a PlayStation controller. " + can);
                s.Twice = file.Bind("Extra binds", s.Name + "DoubleTap", "", "What a double tap on this button does in flight, by the names and places of an Xbox pad. " + can);
                s.Long = file.Bind("Extra binds", s.Name + "Hold", "", "What holding it does. " + can);
            }
        }
        internal static void Reset() { foreach (Spot s in Spots) { if (s.Free) Page.Put(s.Once, ""); Page.Put(s.Twice, ""); Page.Put(s.Long, ""); } }

        // The game reads these for as long as they are down. Its axes are the same.
        private static readonly string[] steady = { "Countermeasures", "Brake", "Axis Modifier", "Free Look", "Cycle Look At" };
        // After the controls have changed.
        internal static void Sort()
        {
            foreach (Spot s in Spots)
            {
                List<string> on = On(s);
                s.Kept = new[] { "Fire", "Pause" }.FirstOrDefault(on.Contains);
                s.AtOnce = on.Any(a => steady.Contains(a) || ReInput.mapping.GetAction(a).type == InputActionType.Axis);
            }
        }
        // What the game has on a button.
        internal static List<string> On(Spot s) { return s.Key.At.SelectMany(e => Pad.Uses(e)).Where(a => !Controls.Ours(a)).Distinct().ToList(); }

        private static readonly string[] wheels = { Controls.Wheel, "Weapon Wheel" };
        internal static string Tap(Spot s) { string t = string.Join(", ", On(s).Where(a => !wheels.Contains(a)).Select(a => Called(a)).ToArray()); return t == "" ? "None" : t; }
        private const string Nozzle = "Nozzle Control";
        // A word about those that their name does not explain. Null for the others.
        internal static string Tip(Spot s, Func<Spot, string> called)
        {
            var tips = new List<string>();
            foreach (bool hold in new[] { true, false })
            {
                Act a = hold ? s.OnLong : s.OnTwice;
                string what = a != null ? a.Id : hold && !s.Never && !s.AtOnce ? Held(s) : null, how = hold ? "Hold" : "Double tap, keep holding";
                if (what == Nozzle || what == "Axis Modifier")
                {
                    string[] with = Spots.Where(x => On(x).Contains("Throttle")).Select(called).ToArray();
                    tips.Add(how + " and move the throttle" + (with.Length == 0 ? "" : " (" + string.Join(" / ", with) + ")") + " to turn nozzles, tilt wings or set the Ibis's fans, on aircraft that have them.");
                }
                else if (what == "Filter Wheel") tips.Add(how + " and point with the right stick to choose a target filter.");
                else if (a != null && a.How == How.Slice) tips.Add(how.Split(',')[0] + " for this filter, again for all targets.");
                else if (a != null && a.How == How.Button) tips.Add(how.Split(',')[0] + " switches this filter on or off, like a click on it beside the map.");
                else if (what == "Toggle Filter") tips.Add("Toggle Target Filter switches the filter off and back on.");
            }
            return tips.Count == 0 ? null : string.Join("\n", tips.Distinct().ToArray());
        }
        // What holding it does if nothing is set here. Null for nothing of its own.
        internal static string Held(Spot s)
        {
            if (Plugin.FlightWheel.Value && s.Key.Same(Pad.Filter)) return "Filter Wheel";
            List<string> on = On(s);
            string wheel = on.FirstOrDefault(a => wheels.Contains(a));
            if (wheel != null) return Called(wheel);
            if (Plugin.NozzlesOn.Value && s.Key.Same(Pad.Nozzle)) return Nozzle;
            Act a0 = all.FirstOrDefault(a => a.How == How.Long && on.Contains(a.Action));
            return a0 == null ? null : a0.Says;
        }

        // ---- in flight ----

        // The filter wheel, the nozzles and the game's wheel each watch a button themselves. Is this press none of theirs?
        internal static bool Takes(Pad.Key k) { return Mine(k).Any(s => s.OnLong != null || s.Taps.Doubling); }
        // Is a tap on it passed on from here?
        internal static bool Passes(Pad.Key k) { return Mine(k).Any(); }
        private static IEnumerable<Spot> Mine(Pad.Key k) { return on0 ? Spots.Where(s => s.Used && (s.Key.Held || s.Key.Up) && s.Key.Same(k)) : Enumerable.Empty<Spot>(); }
        // Must the game not see this button now?
        internal static bool Hides(Spot s) { return on0 && s.Used && (s.Key.Held || s.Key.Up) && !s.Taps.Spent && !s.Through && (!s.AtOnce || s.Taps.Doubling || s.Taps.DoubleEnded); }
        internal static bool Filter;                     // the filter wheel is held open from here
        private static bool on0, onMap;

        // Whether something else of this mod's looks after the button being held.
        private static bool Elsewhere(Spot s)
        {
            return (Plugin.FlightWheel.Value && s.Key.Same(Pad.Filter)) || (Plugin.NozzlesOn.Value && s.Key.Same(Pad.Nozzle) && Nozzles.Turns(Units.Plane)) || (Pad.WheelShares && s.Key.Same(Pad.Wheel));
        }
        internal static void Tick()
        {
            Touchpad.Tick(Spots.Any(s => s.Free && s.Used), Spots.Any(s => s.Free && s.Used && s.Key.Name == "Touchpad Center"));
            on0 = Pad.Ready && Units.Plane != null && !DynamicMap.mapMaximized && !MapPad.Active && !Screens.Busy && !Menus.Showing && !Placer.On;
            // What opens the map from the touchpad closes it too.
            bool map = !on0 && Pad.Ready && DynamicMap.mapMaximized && !Screens.Busy && !Menus.Showing;
            int bound = 0;
            if (on0 || map) foreach (Spot s in Spots) if (s.Free && s.Used) bound |= s.Key.Name == "Touchpad Left" ? 1 : s.Key.Name == "Touchpad Right" ? 2 : 4;
            Touchpad.Bound = bound;
            if (!on0) foreach (Spot s in Spots) if (!map || !s.Free) { Stop(s); Shut(s); s.Taps.Drop(s.Key.Held); }
            if (!on0 && !map) return;
            bool wheel = FilterWheel.Flying || RadialMenuMain.IsInUse();
            float now = Time.unscaledTime, hold = Pad.HoldTime;
            foreach (Spot s in Spots)
            {
                if (map && !s.Free) continue;
                onMap = map;
                Taps t = s.Taps;
                if (s.Going != null && s.Brief) Stop(s);
                // With a wheel open, another button under the thumb is a slip.
                if (!s.Used || (wheel && s.Key.Down)) { Stop(s); Shut(s); t.Drop(s.Key.Held); continue; }
                if (s.Key.Down || (!s.Key.Held && !s.Key.Up)) Shut(s);
                // With nothing but a tap it is a button like any other: at once, and for as long as it is down.
                if (s.OnOnce != null && s.OnTwice == null && s.OnLong == null)
                {
                    t.Drop(s.Key.Held);
                    if (s.Key.Down) Start(s, s.OnOnce);
                    else if (!s.Key.Held) Stop(s);
                    continue;
                }
                t.Tick(s.Key.Held, now, hold, Plugin.DoubleTap.Value, s.OnTwice != null);
                if (t.DoubleBegan) Start(s, s.OnTwice);
                if (t.HoldBegan && !s.AtOnce)
                {
                    if (s.OnLong != null) Start(s, s.OnLong);
                    // The game has not seen the press so far. It gets it now, and from here on sees the button itself.
                    else if (!Elsewhere(s)) { s.Through = true; Pad.Late(On(s), now - hold); }
                }
                if (t.DoubleEnded || t.HoldEnded) Stop(s);
                if (t.Tapped && s.Free) { Start(s, s.OnOnce); s.Brief = true; }
                else if (t.Tapped && !s.AtOnce && !Pad.PassOn(s.Key) && Plugin.FlightWheel.Value && s.Key.Same(Pad.Filter)) Filters.Flip();
            }
        }
        private static void Shut(Spot s) { if (s.Through) { s.Through = false; Pad.Forget(On(s)); } }
        private static void Start(Spot s, Act a)
        {
            Stop(s);
            s.Brief = false;
            if (a == null || (onMap && a.Action != "Map")) return;
            s.Going = a;
            switch (a.How)
            {
                case How.Press: Pad.Give(a.Action); break;
                case How.Long: Pad.GiveLong(a.Action); break;
                case How.Opens: Pad.Given.Add(a.Action); Pad.GiveLong(a.Action); break;
                case How.More: Pad.Push(a.Action, 1f); break;
                case How.Less: Pad.Push(a.Action, -1f); break;
                case How.While: Pad.Given.Add(a.Action); break;
                case How.Filter: Filter = true; break;
                case How.Flip: Filters.Flip(); Filters.Report(null); break;
                case How.Button: Filters.Toggle(a.Button); Filters.Report(a.Button); break;
                case How.Slice: Filters.Switch(a.Place); Filters.Report(null); break;
            }
        }
        private static void Stop(Spot s)
        {
            if (s.Going == null) return;
            if (s.Going.How == How.Filter) Filter = false;
            else if (s.Going.How == How.More || s.Going.How == How.Less) Pad.Release(s.Going.Action);
            else if (s.Going.Action != null) Pad.Given.Remove(s.Going.Action);
            s.Going = null;
        }
    }
}
