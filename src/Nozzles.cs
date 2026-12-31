using UnityEngine;

namespace GamepadOverhaul
{
    // Nozzles, ducts and wings that turn, and the Ibis's thrust fans. The game sets them with the throttle while its "Axis Modifier" is held, which
    // is on D-pad down unless the player has the gear there. Here the right stick is that button while it is held in, so the left thumb goes on
    // flying. A short press on it is still what it was, looking at the target.
    internal static class Nozzles
    {
        internal static bool Held;             // the game takes the modifier to be pressed
        internal static bool Waiting;          // pressed, and not clear yet whether it stays
        private static readonly Press press = new Press();
        private static Aircraft plane;
        private static bool turns;

        // Only aircraft with something to turn. On all others the stick stays as quick as it was.
        internal static bool Turns(Aircraft a)
        {
            if (a == plane) return turns;
            plane = a;
            return turns = a != null && (a.GetComponentInChildren<DuctedThrustSystem>(true) != null || a.GetComponentInChildren<SwivelDuctSystem>(true) != null
                || a.GetComponentInChildren<SwingWingController>(true) != null || a.GetComponentInChildren<TiltWingController>(true) != null
                || a.GetComponentInChildren<CompoundHeloController>(true) != null);
        }

        internal static void Tick()
        {
            bool held = Pad.Nozzle.Held && !Extras.Takes(Pad.Nozzle);
            press.Tick(held, Time.unscaledTime, Pad.HoldTime);
            if (!Plugin.NozzlesOn.Value || !Pad.Ready || DynamicMap.mapMaximized || MapPad.Active || Screens.Busy || !Turns(Units.Plane))
            {
                Held = Waiting = false;
                press.Drop();
                return;
            }
            Waiting = held;
            Held = press.Holding;
            if (press.Tapped && !Extras.Passes(Pad.Nozzle)) Pad.PassOn(Pad.Nozzle);
        }
    }
}
