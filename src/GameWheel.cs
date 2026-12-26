using UnityEngine;

namespace GamepadOverhaul
{
    // The game's own wheel menu, where the player has put it on a button with something that acts at once: a tap does the
    // one, holding it opens the other. On D-pad left, where the game has it, it is alone and nothing is done here.
    internal static class GameWheel
    {
        internal static bool Shared;           // the game asks here whether to open it
        internal static bool Waiting;          // held, so the button does nothing else
        internal static bool Opens;
        private static readonly Press press = new Press();

        internal static void Tick()
        {
            press.Tick(Pad.Wheel.Held, Time.unscaledTime, Mathf.Max(0.2f, PlayerSettings.pressDelay));
            Shared = Pad.Ready && Pad.WheelShares && !Pad.Wheel.Same(Pad.Filter) && Units.Plane != null && !DynamicMap.mapMaximized && !MapPad.Active && !FilterWheel.Flying && !Screens.Busy && !Menus.Showing;
            Opens = Shared && press.HoldBegan;
            Waiting = Shared && Pad.Wheel.Held;
            if (!Shared) { press.Drop(); return; }
            if (press.Tapped) Pad.PassOn(Pad.Wheel);
        }
    }
}
