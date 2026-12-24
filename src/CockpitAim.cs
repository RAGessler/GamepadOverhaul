using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using Unity.Collections;
using UnityEngine;

namespace CouchPilot
{
    // Picking a target by looking at it, with a stick instead of a mouse. The same units as ever can be picked, by the
    // same button and within the same circle. The look slows down near them, and the button takes the one looked at.
    internal static class CockpitAim
    {
        internal static float Speed = 1f;
        private static readonly FieldInfo all = AccessTools.Field(typeof(CombatHUD), "markers");

        // The game's circle is 100 pixels whatever the screen. This is that size on a 1080p screen, as wide on any other.
        private static float Circle { get { return Mathf.Max(100f, 100f * Screen.height / 1080f); } }

        internal static void Tick()
        {
            Speed = 1f;
            if (Plugin.LookSlow.Value <= 0f || !Pad.LastUsed || Pad.Look == Vector2.zero || DynamicMap.mapMaximized || RadialMenuMain.IsInUse() || FilterWheel.Flying || Screens.Busy || Units.Plane == null) return;
            float far;
            if (Closest(out far) != null) Speed = Logic.Slow(far, Circle, Plugin.LookSlow.Value);
        }

        private static Unit Closest(out float far)
        {
            far = Circle;
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft == null || hud.targetDesignator == null) return null;
            Vector2 eye = hud.targetDesignator.transform.position;
            Unit best = null;
            if (hud.drawUnitMarkers)
            {
                foreach (HUDUnitMarker m in (List<HUDUnitMarker>)all.GetValue(hud))
                {
                    if (m == null || m.selected || m.unit == null || m.image == null || !m.image.enabled) continue;
                    float d = Vector2.Distance(m.image.transform.position, eye);
                    if (d < far && !SceneSingleton<TargetListSelector>.i.CheckExclusions(m.unit)) { far = d; best = m.unit; }
                }
                return best;
            }
            // The 3D HUD keeps its markers in a list of its own, which this compiler can only reach by name.
            PhysicalHUDMarkerManager drawn = PhysicalHUDMarkerManager.i;
            if (drawn == null || drawn.ActiveMarkerCount <= 0 || markers == null || asArray == null) return null;
            var now = (NativeArray<PhysicalHUDMarkerManager.MarkerData>)asArray.Invoke(markers.GetValue(drawn, null), null);
            for (int i = 0; i < now.Length; i++)
            {
                PhysicalHUDMarkerManager.MarkerData m = now[i];
                float d = Vector2.Distance(m.screenPos, eye);
                Unit u;
                if (d >= far || !UnitRegistry.TryGetUnit(new PersistentID { Id = m.persistentId }, out u) || u == null || u.disabled || u == hud.aircraft) continue;
                if (hud.IsTargetSelected(u) || SceneSingleton<TargetListSelector>.i.CheckExclusions(u)) continue;
                far = d; best = u;
            }
            return best;
        }
        private static readonly PropertyInfo markers = AccessTools.Property(typeof(PhysicalHUDMarkerManager), "ActiveMarkers");
        private static readonly MethodInfo asArray = markers == null ? null : AccessTools.Method(markers.PropertyType, "AsArray");

        // A tap takes one unit, a hold takes all in the circle. Only the tap is changed.
        [HarmonyPatch(typeof(CombatHUD), "TargetSelect")]
        private static class TapPatch
        {
            private static bool Prefix(CombatHUD __instance, bool __0)
            {
                if (__0 || !Plugin.Closest.Value || !Pad.LastUsed || MapPad.Active || __instance.aircraft == null || BootHandler.IsBooting) return true;
                float far;
                Unit u = Closest(out far);
                if (u == null) return true; // nothing marked there: the game has other ways to look
                __instance.SelectUnit(u);
                return false;
            }
        }
    }
}
