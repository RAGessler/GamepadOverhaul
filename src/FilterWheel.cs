using UnityEngine;

namespace GamepadOverhaul
{
    // The wheel of filters, there while a button is held: D-pad up, in flight and on the map, if the player has not
    // changed it. In flight a tap is what the game has on that button, the next countermeasure, on the map it zooms in. If the player puts the
    // wheel on a button without anything of the game's, a tap goes from the filter to everything and back.
    internal static class FilterWheel
    {
        internal static bool Flying;           // open in flight
        internal static bool Waiting;          // the button is held in flight, so the game must not see it yet
        internal static int Slice = -1, Drops; // what is pointed at, and how many targets that would cost
        private static readonly Press press = new Press();
        private static bool ready, was, extra; // ready: the stick is not just left over from looking around
        private static float pointed;

        // How all three wheels are pointed at. The game's own way: the stick is held on a slice until the button is let go,
        // and near the middle nothing is chosen. The other way: a flick is enough, the choice stays when the stick is let go.
        internal static bool Flick { get { return Plugin.WheelSelection.Value == WheelStick.Flick; } }

        internal static bool Open { get { return Flying || MapPad.Mode == MapPad.State.Wheel; } }
        internal static void Clear() { Slice = -1; Drops = 0; }

        internal static void Point()
        {
            // The game's own figures. For a flick a little more, or the stick springing back would choose the other side.
            int s = Logic.Slice(Pad.Look.x, Pad.Look.y, Filters.Wheel.Count, Flick ? 0.45f : 0.316f);
            if (s >= 0) pointed = Time.unscaledTime;
            else if (!Flick && Time.unscaledTime > pointed + 0.05f) Clear();
            if (s >= 0 && s != Slice) { Slice = s; Drops = Filters.Drops(Filters.Wheel[s]); }
        }
        internal static void Set() { if (Slice >= 0) Filters.Press(Filters.Wheel[Slice]); Clear(); }

        internal static void Tick()
        {
            bool held = Pad.Filter.Held && !Extras.Takes(Pad.Filter), began = Extras.Filter && !extra, ended = !Extras.Filter && extra;
            extra = Extras.Filter;
            bool can = (Plugin.FlightWheel.Value || extra || ended) && Pad.Ready && Units.Plane != null && !DynamicMap.mapMaximized && !MapPad.Active && !RadialMenuMain.IsInUse() && !Screens.Busy;
            if (can && !was) Pad.Bindings();
            was = can;
            press.Tick(held && Plugin.FlightWheel.Value, Time.unscaledTime, Pad.HoldTime);
            if (!can)
            {
                if (Flying) Clear();
                Flying = Waiting = false;
                press.Drop();
                return;
            }
            Waiting = held && Plugin.FlightWheel.Value;
            if (Pad.Filter.Down || began) ready = Pad.Look.magnitude < 0.3f;
            else if (!ready) ready = Pad.Look.magnitude < 0.3f;

            if (press.Tapped && !Flying) { if (!Extras.Passes(Pad.Filter) && !Pad.PassOn(Pad.Filter)) Filters.Flip(); return; }
            if (press.HoldBegan || began) { Flying = true; Clear(); }
            if (!Flying) return;
            if (Pad.Cancel.Down) { Flying = false; Clear(); press.Drop(); }
            else if (press.HoldEnded || ended) { Set(); Flying = false; }
            else if (ready || !Flick) Point();
        }
    }
}
