using System.Reflection;
using HarmonyLib;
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

        // The game's two wheels when a flick is to be enough. The game forgets the choice once the stick has been in the
        // middle for a moment, and it asks here how long that is. As there is no way out by letting the stick go then, B
        // closes them, as it does the filter wheel.
        internal static bool Keeps;            // open, and the choice stays
        internal static bool Deaf;             // the stick does not count: left over from looking around, or springing back
        private static bool ready;
        private static readonly FieldInfo last = AccessTools.Field(typeof(RadialMenuMain), "lastSelection");
        private static readonly MethodInfo close = AccessTools.Method(typeof(RadialMenuMain), "CloseMenu");
        private static void Flicks()
        {
            RadialMenuMain game = SceneSingleton<RadialMenuMain>.i;
            bool was = Keeps;
            Keeps = game != null && FilterWheel.Flick && Pad.LastUsed && RadialMenuMain.IsInUse();
            Deaf = false;
            if (!Keeps) return;
            if (!was) ready = false;
            Vector2? stick = Pad.Pointer;
            if (stick != null)
            {
                if (stick.Value.magnitude < 0.3f) ready = true;
                Deaf = !ready || stick.Value.magnitude < 0.45f;
            }
            last.SetValue(game, Time.realtimeSinceStartup);
            if (Pad.Cancel.Down) close.Invoke(game, null);
        }

        internal static void Tick()
        {
            Flicks();
            bool held = Pad.Wheel.Held && !Extras.Takes(Pad.Wheel);
            press.Tick(held, Time.unscaledTime, Pad.HoldTime);
            Shared = Pad.Ready && Pad.WheelShares && !Pad.Wheel.Same(Pad.Filter) && Units.Plane != null && !DynamicMap.mapMaximized && !MapPad.Active && !FilterWheel.Flying && !Screens.Busy && !Menus.Showing;
            Opens = Shared && press.HoldBegan;
            Waiting = Shared && held;
            if (!Shared) { press.Drop(); return; }
            if (press.Tapped && !Extras.Passes(Pad.Wheel)) Pad.PassOn(Pad.Wheel);
        }
    }
}
