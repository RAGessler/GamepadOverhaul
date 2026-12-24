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
        internal const string Version = "0.2.0";
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> ContactsOn, KeepTargets, MapOn, Hints, Closest, Menus;
        internal static ConfigEntry<float> ContactSeconds, TextSize, MapSpeed, MapSlow, LookSlow;
        internal static ConfigEntry<string> ContactButton, PanelButton;

        private void Awake()
        {
            Log = Logger;
            ContactsOn = Config.Bind("Contacts", "ShowNewContacts", true, "Show a line on the HUD when your side spots an enemy.");
            ContactSeconds = Config.Bind("Contacts", "SecondsNew", 45f, new ConfigDescription("How long a contact counts as new.", new AcceptableValueRange<float>(10f, 180f)));
            KeepTargets = Config.Bind("Contacts", "KeepOtherTargets", false, "Off: the contact button replaces your targets. On: it adds the contact in front of them, and one trigger pull then fires at all of them.");
            MapOn = Config.Bind("Map", "GamepadMap", true, "Crosshair, filter wheel and panel buttons on the big map when it is opened with a gamepad.");
            MapSpeed = Config.Bind("Map", "MoveSpeed", 1f, new ConfigDescription("How fast the right stick moves the map.", new AcceptableValueRange<float>(0.3f, 3f)));
            MapSlow = Config.Bind("Map", "SlowOverUnits", 0.6f, new ConfigDescription("How much the map slows down when a unit is near the crosshair. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            LookSlow = Config.Bind("Cockpit view", "SlowOverUnits", 0.6f, new ConfigDescription("How much the right stick slows down when a unit is near the middle of the view. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
            Closest = Config.Bind("Cockpit view", "TakeTheClosest", true, "On a gamepad the target button takes the unit nearest to the middle of the view. Off: the game's own choice, which also weighs distance and value.");
            Menus = Config.Bind("Menus", "KeepASelection", true, "Keeps a button selected in menus and pop-ups, so that a gamepad is never stuck.");
            Hints = Config.Bind("Map", "ShowButtonHints", true, "Show what the buttons do under the map.");
            TextSize = Config.Bind("Display", "TextSize", 1f, new ConfigDescription("Size of this mod's text. Turn it up for a TV.", new AcceptableValueRange<float>(0.6f, 2.5f)));
            ContactButton = Config.Bind("Buttons", "ContactButton", "D-Pad Left", "Tap for the next new contact, hold on the map for the filter wheel. The log lists your controller's button names. Needs a restart.");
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
                Contacts.Tick();
                MapPad.Tick();
                CockpitAim.Tick();
                MenuPad.Tick();
            }
            catch (Exception ex) { Fail(ex); MapPad.Leave(); Pad.Block(false, false); }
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
        private void OnDestroy() { MapPad.Leave(); }
    }
}
