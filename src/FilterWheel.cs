using UnityEngine;

namespace GamepadOverhaul
{
    // The wheel of filters, there while a button is held, the same one on the map and in flight: D-pad left, if the
    // player has not changed it. In flight a tap goes from the filter to everything and back, unless the player has given
    // that button something of the game's as well: then the tap is the game's.
    internal static class FilterWheel
    {
        internal static bool Flying;           // open in flight
        internal static bool Waiting;          // the button is held in flight, so the game must not see it yet
        internal static int Slice = -1, Drops; // what is pointed at, and how many targets that would cost
        private static readonly Press press = new Press();
        private static bool ready, was;        // ready: the stick is not just left over from looking around

        internal static bool Open { get { return Flying || MapPad.Mode == MapPad.State.Wheel; } }
        internal static void Clear() { Slice = -1; Drops = 0; }

        // Letting go of the stick keeps the choice.
        internal static void Point()
        {
            int s = Logic.Slice(Pad.Look.x, Pad.Look.y, Filters.Names.Length, 0.45f);
            if (s >= 0 && s != Slice) { Slice = s; Drops = Filters.Drops(Filters.Names[s]); }
        }
        internal static void Set() { if (Slice >= 0) Filters.Apply(Filters.Names[Slice]); Clear(); }

        internal static void Tick()
        {
            bool can = Plugin.FlightWheel.Value && Pad.Ready && Units.Plane != null && !DynamicMap.mapMaximized && !MapPad.Active && !RadialMenuMain.IsInUse() && !Screens.Busy;
            if (can && !was) Pad.Bindings();
            was = can;
            press.Tick(Pad.Filter.Held, Time.unscaledTime, Mathf.Max(0.2f, PlayerSettings.pressDelay));
            if (!can)
            {
                if (Flying) Clear();
                Flying = Waiting = false;
                press.Drop();
                return;
            }
            Waiting = Pad.Filter.Held;
            if (Pad.Filter.Down) ready = Pad.Look.magnitude < 0.3f;
            else if (!ready) ready = Pad.Look.magnitude < 0.3f;

            if (press.Tapped) { if (!Pad.PassOn(Pad.Filter)) Filters.Flip(); return; }
            if (press.HoldBegan) { Flying = true; Clear(); }
            if (!Flying) return;
            if (Pad.Cancel.Down) { Flying = false; Clear(); press.Drop(); }
            else if (press.HoldEnded) { Set(); Flying = false; }
            else if (ready) Point();
        }
    }
}
