using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Rewired;
using Rewired.Glyphs;
using Steamworks;
using UnityEngine;

namespace GamepadOverhaul
{
    public enum NintendoButtons { SamePlaces, SameLetters }

    // Steam hands every controller to the game as an Xbox one. It does say which one it really is, so the button pictures
    // can be the right ones, and on a Nintendo pad, where A and B and X and Y are the other way round, the buttons
    // can stay in the places they have on an Xbox pad.
    internal static class Kind
    {
        internal static PadLook Now = PadLook.Xbox;
        internal static bool Swapped;
        internal static Func<int, int> Ask = FromSteam.Type; // which controller sits behind this Xbox slot, as Steam counts them; -1 if there is no telling
        private static int slot = -1;
        private static float next;
        private static bool refused;
        internal static void Again() { next = 0f; } // a setting has changed

        internal static void Tick(Joystick stick)
        {
            if (stick == null) { slot = -1; next = 0f; Driver.At = -1; return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 2f;
            slot = Slot(stick);
            PadLook look = PadLook.Xbox;
            if (slot >= 0) look = Plugin.Look.Value != PadLook.Auto ? Plugin.Look.Value : Steam(slot);
            bool swap = look == PadLook.Nintendo && Plugin.Places.Value == NintendoButtons.SamePlaces;
            Driver.Swap(slot, swap);
            Driver.At = slot;
            if (look == Now && swap == Swapped) return;
            Now = look; Swapped = swap;
            Plugin.Log.LogInfo("Buttons shown as " + look + (look != PadLook.Nintendo ? "" : swap ? ", in the places they have on an Xbox pad" : ", by their letters"));
            Pad.Stale = true;
            ReInput.glyphs.Reload(); // it keeps the pictures it has looked up once
        }

        private static PadLook Steam(int at)
        {
            try { return Logic.Look(Ask(at)); }
            catch (Exception ex) // Steam is not there, or not yet
            {
                next += 3f;
                if (!refused) Plugin.Log.LogInfo("Steam does not say which controller this is: " + ex.Message);
                refused = true;
                return PadLook.Xbox;
            }
        }

        // The Xbox slot of this controller, or -1 if the game does not have it from the Xbox driver.
        private static int Slot(Joystick stick)
        {
            object more = stick.extension;
            PropertyInfo at = more == null || more.GetType().Name != "XInputControllerExtension" ? null : AccessTools.Property(more.GetType(), "userIndex");
            return at == null ? -1 : (int)at.GetValue(more, null);
        }

        private static class FromSteam
        {
            private static bool begun;
            private static string told;
            internal static int Type(int at)
            {
                if (!begun) { begun = SteamInput.Init(false); if (!begun) return -1; }
                InputHandle_t pad = SteamInput.GetControllerForGamepadIndex(at);
                int type = pad.m_InputHandle == 0 ? -1 : (int)SteamInput.GetInputTypeForHandle(pad);
                string now = "Steam: slot " + at + " is " + (type < 0 ? "not one of its own" : ((ESteamInputType)type).ToString());
                if (type >= 0) now += ", A B X Y are " + string.Join(" ", new[] { EXboxOrigin.k_EXboxOrigin_A, EXboxOrigin.k_EXboxOrigin_B, EXboxOrigin.k_EXboxOrigin_X, EXboxOrigin.k_EXboxOrigin_Y }.Select(o => SteamInput.GetActionOriginFromXboxOrigin(pad, o).ToString().Replace("k_EInputActionOrigin_", "")).ToArray());
                if (now != told) { told = now; Plugin.Log.LogInfo(now); }
                return type;
            }
        }

        // The game's own pictures, looked up under the name of the real controller.
        [HarmonyPatch]
        private static class Pictures
        {
            private static MethodBase TargetMethod() { return typeof(GlyphProvider).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name.EndsWith("TryGetGlyph")); }
            private static readonly FieldInfo has = AccessTools.Field(typeof(GlyphProvider), "_glyphs");
            private static void Prefix(GlyphProvider __instance, ref string __0)
            {
                string other = Logic.Picture(__0, Now, Swapped);
                if (other != null && ((Dictionary<string, object>)has.GetValue(__instance)).ContainsKey(other)) __0 = other;
            }
        }

        // Their names, where the game writes them out, as on its controls screen.
        [HarmonyPatch(typeof(ActionElementMap), "elementIdentifierName", MethodType.Getter)]
        private static class Names
        {
            private static void Postfix(ActionElementMap __instance, ref string __result) { ControllerMap map = __instance.controllerMap; if (map != null && map.controllerType == ControllerType.Joystick && Pad.Stick != null && map.controllerId == Pad.Stick.id) __result = Logic.Name(__result, Now, Swapped); }
        }
        [HarmonyPatch(typeof(Rewired.UI.ControlMapper.LanguageData), "GetElementIdentifierName", new[] { typeof(Controller), typeof(int), typeof(AxisRange) })]
        private static class NamesAsked
        {
            private static void Postfix(Controller __0, ref string __result) { if (Pad.Stick != null && __0 == Pad.Stick) __result = Logic.Name(__result, Now, Swapped); }
        }

        // Between the Xbox driver and everything in the game that reads a controller.
        internal static class Driver
        {
            private static readonly bool[] swap = new bool[4];
            private static bool found;
            internal static volatile int At = -1;                  // the slot of the controller in hand
            internal static void Swap(int at, bool on) { for (int i = 0; i < swap.Length; i++) swap[i] = on && found && i == at; }

            // Its names are scrambled anew with each version of the library, so it is known by what it calls.
            internal static void Patch(Harmony h)
            {
                try
                {
                    Assembly lib = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Rewired_Windows") ?? Assembly.Load("Rewired_Windows");
                    HashSet<MethodBase> asked = new HashSet<MethodBase>();
                    List<MethodInfo> maybe = new List<MethodInfo>();
                    foreach (Type t in lib.GetTypes())
                    {
                        List<MethodInfo> own = t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(Takes).ToList();
                        List<MethodInfo> native = own.Where(m => Entry(m) == "XInputGetState").ToList();
                        if (native.Count == 0) continue;
                        asked.UnionWith(native.Cast<MethodBase>());
                        maybe.AddRange(own.Where(m => Entry(m) == null));
                    }
                    // Those that try out one version of the driver call one of them, the one in use picks from all.
                    MethodInfo use = maybe.FirstOrDefault(m => PatchProcessor.ReadMethodBody(m).Count(i => i.Value is MethodBase && asked.Contains((MethodBase)i.Value)) > 1);
                    if (use == null) { Plugin.Log.LogWarning("The buttons of a Nintendo controller cannot be put in their Xbox places with this version of the game"); return; }
                    h.Patch(use, postfix: new HarmonyMethod(typeof(Driver), "After"));
                    found = true;
                }
                catch (Exception ex) { Plugin.Log.LogError(ex); }
            }
            private static bool Takes(MethodInfo m)
            {
                ParameterInfo[] p = m.GetParameters();
                return m.ReturnType == typeof(int) && p.Length == 2 && p[0].ParameterType == typeof(int) && p[1].ParameterType == typeof(void).MakePointerType();
            }
            private static string Entry(MethodInfo m)
            {
                if ((m.Attributes & MethodAttributes.PinvokeImpl) == 0) return null;
                DllImportAttribute from = (DllImportAttribute)Attribute.GetCustomAttribute(m, typeof(DllImportAttribute));
                return from == null || from.EntryPoint == null ? "" : from.EntryPoint;
            }
            // The buttons are the two bytes after the four that count the answers.
            private static void After(int __0, IntPtr __1, int __result)
            {
                if (__result != 0 || __1 == IntPtr.Zero || __0 < 0 || __0 >= swap.Length) return;
                ushort was = unchecked((ushort)Marshal.ReadInt16(__1, 4)), now = was;
                if (__0 == At) now = Touchpad.Heard(now);
                if (swap[__0]) now = Logic.Crossed(now);
                if (now != was) Marshal.WriteInt16(__1, 4, unchecked((short)now));
            }
        }
    }
}
