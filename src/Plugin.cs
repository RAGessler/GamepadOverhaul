using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GamepadOverhaul
{
    [BepInPlugin("ragessler.gamepadoverhaul", "Gamepad Overhaul", Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal const string Version = "0.13.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> FlightWheel, ClearWheels, NozzlesOn, OrdersOn, MapOn, Hints, Closest, LookMark, MenusOn, AcceptWithA;
        internal static ConfigEntry<PadLook> Look;
        internal static ConfigEntry<NintendoButtons> Places;
        internal static ConfigEntry<float> TextSize, MapSpeed, MapSlow, MapSnap, LookSlow, LookSnap, WheelAcross, WheelUp, WheelSize, DoubleTap;
        internal static ConfigEntry<WheelStick> WheelSelection;
        internal static readonly ConfigEntry<string>[] Presets = new ConfigEntry<string>[Filters.Usual.Length + Filters.Most], Icons = new ConfigEntry<string>[Filters.Usual.Length + Filters.Most];

        private void Awake()
        {
            Log = Logger;
            MapOn = Config.Bind("Map", "GamepadMap", true, "Crosshair, filter wheel and panel buttons on the big map when it is opened with a gamepad.");
            MapSpeed = Config.Bind("Map", "MoveSpeed", 1f, new ConfigDescription("How fast the right stick moves the map.", new AcceptableValueRange<float>(0.3f, 3f)));
            MapSlow = Config.Bind("Map", "SlowOverUnits", 0.6f, new ConfigDescription("How much the map slows down when a unit is near the crosshair. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            MapSnap = Config.Bind("Map", "SnapToUnits", 0.7f, new ConfigDescription("How strongly the crosshair is drawn to a unit once the stick is let go. 0 is off.", new AcceptableValueRange<float>(0f, 1.5f)));
            FlightWheel = Config.Bind("Cockpit view", "FilterWheel", true, "Hold D-pad up in flight for the filter wheel. A tap is still the next countermeasure.");
            ClearWheels = Config.Bind("Cockpit view", "ClearWheels", true, "The game's two wheels and the filter wheel a little larger and less see-through, the names of the weapons on the weapon wheel and the one in use in yellow. Off: as the game draws them.");
            WheelSize = Config.Bind("Cockpit view", "WheelSize", 1.25f, new ConfigDescription("How large the three wheels are with ClearWheels, against the game's.", new AcceptableValueRange<float>(1f, 1.5f)));
            WheelSelection = Config.Bind("Cockpit view", "WheelSelection", WheelStick.Flick, "How the weapon wheel, the aircraft wheel and the filter wheel are pointed at. Hold: as the game does it, the stick is held on a slice until the button is let go. Flick: move the stick once, the choice stays when the stick is let go, and B closes the wheel without choosing.");
            DoubleTap = Config.Bind("Extra binds", "DoubleTapTime", 0.25f, new ConfigDescription("How soon the second tap has to come, in seconds. On a button with a double tap, a single tap waits as long before it acts.", new AcceptableValueRange<float>(0.15f, 0.5f)));
            Extras.Bind(Config);
            WheelAcross = Config.Bind("Filter wheel", "Horizontal", 0.8f, new ConfigDescription("Where the filter wheel opens in flight. -1 is the left edge, 0 the middle, 1 the right edge. On the map it is always at the crosshair.", new AcceptableValueRange<float>(-1f, 1f)));
            WheelUp = Config.Bind("Filter wheel", "Vertical", 0f, new ConfigDescription("The same from bottom (-1) to top (1).", new AcceptableValueRange<float>(-1f, 1f)));
            for (int i = 0; i < Presets.Length; i++)
            {
                Presets[i] = Config.Bind("Filter wheel", "Slice" + (i + 2), i < Filters.Usual.Length ? Filters.Usual[i] : "", (i < Filters.Usual.Length ? "" : "One more, if you want it. Empty: not there. ") + "Clockwise, the first one is always ALL. A name, a colon and the game's filter buttons that are on: ENEMY, FRIENDLY, AIR, BLD, GND, MSL, SHP, and for vehicles LCV, TRUCK, UGV, AFV, MBT, ART, AAA, IR SAM, R SAM, RDR. No kind of vehicle named: all of them. LASER: only what is lased. HUD: as the HUD mode has it, whatever else is named. In the game: Settings, Gamepad, Filter Wheel Presets.");
                Icons[i] = Config.Bind("Filter wheel", "Slice" + (i + 2) + "Icon", Filters.Auto, "Its picture. auto: by what it lets through. name: its name instead. Or one of: " + string.Join(", ", Array.ConvertAll(Filters.Pictures, Logic.Short0)) + ".");
            }
            for (int i = 0; i < Presets.Length; i++)
            {
                Presets[i].SettingChanged += delegate { Filters.Load(); };
                Icons[i].SettingChanged += delegate { Filters.Load(); };
            }
            Filters.Load();
            NozzlesOn = Config.Bind("Cockpit view", "NozzlesOnRightStick", true, "Aircraft with nozzles or wings that turn, and the Ibis with its fans: hold the right stick in, and the throttle buttons move them. The buttons themselves are set in the game, under Settings, Controls, Gamepad Overhaul.");
            OrdersOn = Config.Bind("Map", "Orders", true, "With units of your own side selected, a button sends them to the crosshair, as a right click does, and halts them when held.");
            LookSlow = Config.Bind("Cockpit view", "SlowOverUnits", 0.6f, new ConfigDescription("How much the right stick slows down when a unit is near the middle of the view. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            LookSnap = Config.Bind("Cockpit view", "SnapToUnits", 0.7f, new ConfigDescription("How far from a unit the view still settles on it once the right stick is let go. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            LookMark = Config.Bind("Cockpit view", "HighlightTheClosest", true, "On a gamepad the icon of the unit the target button would take is brighter and a little larger.");
            Closest = Config.Bind("Cockpit view", "TakeTheClosest", true, "On a gamepad the target button takes the unit nearest to the middle of the view. Off: the game's own choice, which also weighs distance and value.");
            MenusOn = Config.Bind("Menus", "GamepadMenus", true, "A frame that moves over everything a mouse could click, in all menus but the mission editor.");
            Hints = Config.Bind("Map", "ShowButtonHints", true, "Show what the buttons do, on the map and in the menus.");
            TextSize = Config.Bind("Display", "TextSize", 1f, new ConfigDescription("Size of this mod's text. Turn it up for a TV.", new AcceptableValueRange<float>(0.6f, 2.5f)));
            Look = Config.Bind("Controller", "ButtonPictures", PadLook.Auto, "Which controller's buttons the game and this mod show. Auto: the one Steam says it is.");
            Places = Config.Bind("Controller", "NintendoButtons", NintendoButtons.SamePlaces, "On a Nintendo controller. SamePlaces: each button does what the one in the same place does on an Xbox controller. SameLetters: what the one with the same letter does. If Steam's own Use Nintendo Button Layout already puts them in their places, choose SameLetters.");
            AcceptWithA = Config.Bind("Controller", "AcceptWithA", true, "What presses things in menus and in the panels beside the map. true: the button other games use on that controller, A on Xbox, Cross on PlayStation, A on the right with B below for back on Nintendo. false: X (Square, the left button), which also targets. In flight and on the map targets are on X either way. If Select or Back is moved to another button in the game's controls, menus go by that instead.");
            AcceptWithA.SettingChanged += delegate { Pad.Stale = true; };

            Harmony h = new Harmony("ragessler.gamepadoverhaul");
            h.PatchAll(typeof(Plugin).Assembly);
            Pad.Patch(h);
            Kind.Driver.Patch(h);
            GameObject go = new GameObject("GamepadOverhaul");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
            Log.LogInfo("Gamepad Overhaul " + Version);
        }
    }

    public enum WheelStick { Hold, Flick }

    // Ahead of the game's own scripts, so that they see this frame's buttons the way the map wants them.
    [DefaultExecutionOrder(-5000)]
    internal sealed class Runner : MonoBehaviour
    {
        private float quiet;
        private void Update()
        {
            try
            {
                Pad.Read();
                Extras.Tick();
                FilterWheel.Tick();
                GameWheel.Tick();
                Nozzles.Tick();
                MapPad.Tick();
                CockpitAim.Tick();
                Placer.Tick();
                Menus.Tick();
                Page.Tick();
            }
            catch (Exception ex) { Fail(ex); MapPad.Leave(); Placer.Stop(); Menus.Leave(); Pad.Block(false, false); }
            NoCursor.Tick();
        }
        private void LateUpdate()
        {
            try { CockpitAim.Flat(); Screens.Draw(); }
            catch (Exception ex) { Fail(ex); }
        }
        private void Fail(Exception ex)
        {
            if (Time.unscaledTime < quiet) return;
            quiet = Time.unscaledTime + 10f;
            Plugin.Log.LogError(ex);
        }
        private void OnDestroy() { Touchpad.Stop(); Placer.Stop(); Page.Save(); MapPad.Leave(); Menus.Leave(); NoCursor.Tick(); }
    }

    // No mouse cursor while the map or a menu is on the gamepad. One place for both: when each had its own, the one that
    // closed brought back the cursor the other had just put away, and it stayed until the mouse was clicked.
    // The game does not fire while a cursor shows, if the player has set it so.
    internal static class NoCursor
    {
        private static readonly System.Reflection.FieldInfo forced = AccessTools.Field(typeof(CursorManager), "forceHidden");
        private static bool ours;
        internal static void Tick()
        {
            if (MapPad.Active || Menus.Active) { ours = true; if (CursorManager.Visible || !(bool)forced.GetValue(null)) CursorManager.ForceHidden(true); }
            else if (ours) { ours = false; CursorManager.ForceHidden(GameplayUI.UIHidden); }
        }
    }
}
