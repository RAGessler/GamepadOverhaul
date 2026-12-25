using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CouchPilot
{
    [BepInPlugin("ragessler.couchpilot", "Couch Pilot", Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal const string Version = "0.7.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> FlightWheel, NozzlesOn, OrdersOn, MapOn, Hints, Closest, MenusOn, KeepZoom;
        internal static ConfigEntry<float> TextSize, MapSpeed, MapSlow, MapSnap, LookSlow;
        internal static ConfigEntry<string> FilterButton, PanelButton, SelectButton, OrderButton, BackButton;

        private void Awake()
        {
            Log = Logger;
            MapOn = Config.Bind("Map", "GamepadMap", true, "Crosshair, filter wheel and panel buttons on the big map when it is opened with a gamepad.");
            MapSpeed = Config.Bind("Map", "MoveSpeed", 1f, new ConfigDescription("How fast the right stick moves the map.", new AcceptableValueRange<float>(0.3f, 3f)));
            MapSlow = Config.Bind("Map", "SlowOverUnits", 0.6f, new ConfigDescription("How much the map slows down when a unit is near the crosshair. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            MapSnap = Config.Bind("Map", "SnapToUnits", 0.7f, new ConfigDescription("How strongly the crosshair is drawn to a unit once the stick is let go. 0 is off.", new AcceptableValueRange<float>(0f, 1.5f)));
            KeepZoom = Config.Bind("Map", "RememberZoom", true, "The map opens as far zoomed in as it was when it was closed. The game itself starts over each time.");
            FlightWheel = Config.Bind("Cockpit view", "FilterWheel", true, "Hold D-pad up in flight for the filter wheel. A tap still changes the countermeasure.");
            NozzlesOn = Config.Bind("Cockpit view", "NozzlesOnRightStick", true, "Aircraft with nozzles or wings that turn: hold the right stick in, and the throttle buttons turn them.");
            OrdersOn = Config.Bind("Map", "Orders", true, "With units of your own side selected, A sends them to the crosshair, as a right click does, and A held halts them.");
            LookSlow = Config.Bind("Cockpit view", "SlowOverUnits", 0.6f, new ConfigDescription("How much the right stick slows down when a unit is near the middle of the view. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            Closest = Config.Bind("Cockpit view", "TakeTheClosest", true, "On a gamepad the target button takes the unit nearest to the middle of the view. Off: the game's own choice, which also weighs distance and value.");
            MenusOn = Config.Bind("Menus", "GamepadMenus", true, "A frame that moves over everything a mouse could click, in all menus but the mission editor.");
            SelectButton = Config.Bind("Buttons", "SelectButton", "X", "Selects on the map and presses in menus. Needs a restart.");
            OrderButton = Config.Bind("Buttons", "OrderButton", "A", "On the map: sends the selected units of your own side to the crosshair. Needs a restart.");
            BackButton = Config.Bind("Buttons", "BackButton", "B", "One step back in menus. Needs a restart.");
            Hints = Config.Bind("Map", "ShowButtonHints", true, "Show what the buttons do under the map.");
            TextSize = Config.Bind("Display", "TextSize", 1f, new ConfigDescription("Size of this mod's text. Turn it up for a TV.", new AcceptableValueRange<float>(0.6f, 2.5f)));
            FilterButton = Config.Bind("Buttons", "FilterButton", "D-Pad Left", "On the map: hold for the filter wheel, tap for the previous enemy. The log lists your controller's button names. Needs a restart.");
            PanelButton = Config.Bind("Buttons", "PanelButton", "Right Stick Button", "On the map: step into the buttons beside it. Needs a restart.");

            Harmony h = new Harmony("ragessler.couchpilot");
            h.PatchAll(typeof(Plugin).Assembly);
            Pad.Patch(h);
            GameObject go = new GameObject("CouchPilot");
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
            Log.LogInfo("Couch Pilot " + Version);
        }
    }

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
                FilterWheel.Tick();
                Nozzles.Tick();
                MapPad.Tick();
                CockpitAim.Tick();
                Menus.Tick();
            }
            catch (Exception ex) { Fail(ex); MapPad.Leave(); Menus.Leave(); Pad.Block(false, false); }
        }
        private void LateUpdate()
        {
            try { Screens.Draw(); }
            catch (Exception ex) { Fail(ex); }
        }
        private void Fail(Exception ex)
        {
            if (Time.unscaledTime < quiet) return;
            quiet = Time.unscaledTime + 10f;
            Plugin.Log.LogError(ex);
        }
        private void OnDestroy() { MapPad.Leave(); Menus.Leave(); }
    }
}
