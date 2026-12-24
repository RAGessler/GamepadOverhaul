using UnityEngine;

namespace CouchPilot
{
    // The wheel of filters, there while a button is held: D-pad left on the map, D-pad up in flight. Up is the one
    // direction the game has no wheel on. A tap on it still changes the countermeasure.
    internal static class FilterWheel
    {
        internal static bool Flying;           // open in flight
        internal static bool Waiting;          // up is held in flight, so the game must not see it yet
        internal static int Slice = -1, Drops; // what is pointed at, and how many targets that would cost
        private static readonly Press up = new Press();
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
            up.Tick(Pad.Above.Held, Time.unscaledTime, Mathf.Max(0.2f, PlayerSettings.pressDelay));
            if (!can)
            {
                if (Flying) Clear();
                Flying = Waiting = false;
                up.Drop();
                return;
            }
            Waiting = Pad.Above.Held;
            if (Pad.Above.Down) ready = Pad.Look.magnitude < 0.3f;
            else if (!ready) ready = Pad.Look.magnitude < 0.3f;

            if (up.Tapped) { Pad.PassOn(Pad.Above); return; }
            if (up.HoldBegan) { Flying = true; Clear(); }
            if (!Flying) return;
            if (Pad.Cancel.Down) { Flying = false; Clear(); up.Drop(); }
            else if (up.HoldEnded) { Set(); Flying = false; }
            else if (ready) Point();
        }
    }
}
