using UnityEngine;

namespace CouchPilot
{
    // The wheel of filters. On the map it is there while the button is held. In flight a tap opens it, because a hold
    // is the game's own wheel menu, and the left thumb goes straight back to flying.
    internal static class FilterWheel
    {
        internal static bool Flying;           // open in flight
        internal static int Slice = -1, Drops; // what is pointed at, and how many targets that would cost
        private static readonly Press tap = new Press();
        private static bool ready;             // the stick has been in the middle since it opened
        private static float until;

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
            float now = Time.unscaledTime;
            tap.Tick(Pad.Left.Held, now, Mathf.Max(0.25f, PlayerSettings.pressDelay));
            if (!Plugin.FlightWheel.Value || !Pad.Ready || Units.Plane == null || DynamicMap.mapMaximized || MapPad.Active || RadialMenuMain.IsInUse() || Screens.Busy)
            {
                if (Flying) { Flying = false; Clear(); }
                tap.Drop();
                return;
            }
            if (!Flying)
            {
                if (!tap.Tapped) return;
                Flying = true; ready = false; until = now + 4f;
                Clear();
                Pad.Bindings();
            }
            else if (Pad.Left.Down || Pad.Cancel.Down) { Flying = false; Clear(); tap.Drop(); return; }

            float push = Pad.Look.magnitude;
            if (!ready) { ready = push < 0.25f; if (now > until) { Flying = false; Clear(); } return; }
            Point();
            if (push >= 0.25f) until = now + 4f;
            else if (Slice >= 0) { Set(); Flying = false; }
            else if (now > until) { Flying = false; Clear(); }
        }
    }
}
