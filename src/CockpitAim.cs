using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.PhysicalHUD;
using Unity.Collections;
using UnityEngine;

namespace GamepadOverhaul
{
    // Picking a target by looking at it, with a stick instead of a mouse. The same units as ever can be picked, by the
    // same button and within the same circle. The look slows down near them and settles on one when the stick is let go,
    // and the button takes the one looked at, whose icon is lit up.
    internal static class CockpitAim
    {
        internal static float Speed = 1f;
        private static readonly FieldInfo all = AccessTools.Field(typeof(CombatHUD), "markers");

        // The game's circle is 100 pixels whatever the screen. This is that size on a 1080p screen, as wide on any other.
        private static float Circle { get { return Mathf.Max(100f, 100f * Screen.height / 1080f); } }

        internal static void Tick()
        {
            Speed = 1f;
            if (!Looking) { turned = false; drawn = null; return; }
            float far;
            Vector2 at;
            if (Plugin.LookSlow.Value > 0f && Pad.Look != Vector2.zero && Closest(Eye, out far, out at) != null) Speed = Logic.Slow(far, Circle, Plugin.LookSlow.Value);
            Settle();
        }
        private static bool Looking { get { return Pad.LastUsed && SceneSingleton<CombatHUD>.i != null && Units.Plane != null && !DynamicMap.mapMaximized && !RadialMenuMain.IsInUse() && !FilterWheel.Flying && !Screens.Busy && !Menus.Showing; } }

        // ---- the look settles on a unit once the stick is let go beside it, like the crosshair on the map ----

        private static readonly FieldInfo panF = AccessTools.Field(typeof(CameraCockpitState), "panView"), tiltF = AccessTools.Field(typeof(CameraCockpitState), "tiltView"), lockF = AccessTools.Field(typeof(CameraCockpitState), "padLock");
        private static bool turned;            // the stick has turned the head since it last settled
        private static Unit drawn;             // what it is settling on
        private static float until;
        private static void Settle()
        {
            CameraStateManager cam = SceneSingleton<CameraStateManager>.i;
            // The stick pushed in looks ahead again or follows a target, both the game's own. No pull away from that.
            if (Plugin.LookSnap.Value <= 0f || cam == null || cam.currentState != cam.cockpitState || cam.mainCamera == null || PlayerSettings.useTrackIR || PlayerSettings.virtualJoystickEnabled
                || (bool)lockF.GetValue(cam.cockpitState) || GameManager.playerInput.GetButton("Center") || Pad.Main.Down) { turned = false; drawn = null; return; }
            if (Pad.Look.magnitude > 0.05f) turned = true; // also a gentle push, which is how one aims
            if (Pad.Look.magnitude > 0.03f) { drawn = null; return; }
            if (!turned && drawn == null) return;

            // The view trails behind these two, so what counts is where it will come to rest.
            float pan = (float)panF.GetValue(cam.cockpitState), tilt = (float)tiltF.GetValue(cam.cockpitState), per = 2f * Mathf.Tan(cam.mainCamera.fieldOfView * Mathf.Deg2Rad / 2f) / Screen.height;
            Vector3 now = cam.transform.localEulerAngles;
            float restX = Mathf.DeltaAngle(now.y, pan), restY = Mathf.DeltaAngle(now.x, tilt), lean = Mathf.Max(0.3f, Mathf.Cos(now.x * Mathf.Deg2Rad));
            Vector2 rest = new Vector2(Mathf.Tan(Mathf.Clamp(restX * lean, -60f, 60f) * Mathf.Deg2Rad), -Mathf.Tan(Mathf.Clamp(restY, -60f, 60f) * Mathf.Deg2Rad)) / per, at;
            float far;
            Unit u = Closest(Eye + rest, out far, out at, turned ? null : drawn); // once chosen it stays the same one
            if (turned) { turned = false; drawn = far < Circle * Plugin.LookSnap.Value ? u : null; until = Time.unscaledTime + 1.2f; }
            // It settles and that is all: staying on a target while flying is what the game's own button is for.
            if (drawn == null || u == null || Time.unscaledTime > until) { drawn = null; return; }
            Vector2 off = at - Eye;
            float part = Mathf.Min(1f, 7f * Mathf.Max(0.5f, Plugin.LookSnap.Value) * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            panF.SetValue(cam.cockpitState, pan + (Mathf.Atan(off.x * per) * Mathf.Rad2Deg / lean - restX) * part);
            tiltF.SetValue(cam.cockpitState, tilt + (-Mathf.Atan(off.y * per) * Mathf.Rad2Deg - restY) * part);
        }

        // ---- the game's own icon of what the target button would take is lit up ----

        private const float Bigger = 1.25f;
        private static bool Marking { get { return Plugin.LookMark.Value && Plugin.Closest.Value && Looking; } }
        // Paler reads as brighter, but all white would be lost over snow and cloud.
        private static Color Lit(Color c) { Color l = Color.Lerp(c, Color.white, 0.35f); l.a = 1f; return l; }

        // The 3D HUD works out all its icons anew each frame and then draws them in one go. This is in between.
        [HarmonyPatch(typeof(PhysicalHUDMarkerManager), "Refresh")]
        private static class IconPatch
        {
            private static readonly FieldInfo job = AccessTools.Field(typeof(PhysicalHUDMarkerManager), "jobHandle");
            private static float quiet;
            private static void Prefix(PhysicalHUDMarkerManager __instance)
            {
                CombatHUD hud = SceneSingleton<CombatHUD>.i;
                if (hud == null || hud.drawUnitMarkers || !Marking) return;
                try
                {
                    ((Unity.Jobs.JobHandle)job.GetValue(__instance)).Complete(); // the game does this first thing too
                    float far;
                    Vector2 at;
                    Unit u = Closest(Eye, out far, out at);
                    if (u == null) return;
                    var now = (NativeArray<PhysicalHUDMarkerManager.MarkerData>)asArray.Invoke(markers.GetValue(__instance, null), null);
                    for (int i = 0; i < now.Length; i++)
                    {
                        PhysicalHUDMarkerManager.MarkerData m = now[i];
                        if (m.persistentId != u.persistentID.Id) continue;
                        m.color = Lit(m.color);
                        m.pixelSize *= Bigger;
                        now[i] = m;
                    }
                }
                catch (System.Exception ex) { if (Time.unscaledTime > quiet) { quiet = Time.unscaledTime + 10f; Plugin.Log.LogError(ex); } }
            }
        }

        // The flat HUD keeps a picture for each, and only colours it when something about the unit changes.
        private static HUDUnitMarker flat;
        private static Color glow;
        private static readonly MethodInfo colour = AccessTools.Method(typeof(HUDUnitMarker), "UpdateColor");
        internal static void Flat()
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            HUDUnitMarker on = null;
            if (hud != null && hud.drawUnitMarkers && Marking)
            {
                float far;
                Vector2 at;
                Unit u = Closest(Eye, out far, out at);
                if (u != null) on = ((List<HUDUnitMarker>)all.GetValue(hud)).Find(m => m != null && m.unit == u);
            }
            if (flat != null && flat != on && flat.image != null && flat.unit != null) colour.Invoke(flat, null);
            if (on != null && (on != flat || on.image.color != glow)) on.image.color = glow = Lit(on.image.color);
            flat = on;
        }

        private static Vector2 Eye { get { CombatHUD hud = SceneSingleton<CombatHUD>.i; return hud == null || hud.targetDesignator == null ? Vector2.zero : (Vector2)hud.targetDesignator.transform.position; } }
        private static Unit Closest(Vector2 eye, out float far, out Vector2 at, Unit only = null)
        {
            far = only == null ? Circle : Circle * 3f; at = Vector2.zero;
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft == null || hud.targetDesignator == null) return null;
            Unit best = null;
            if (hud.drawUnitMarkers)
            {
                foreach (HUDUnitMarker m in (List<HUDUnitMarker>)all.GetValue(hud))
                {
                    if (m == null || m.selected || m.unit == null || m.image == null || !m.image.enabled || (only != null && m.unit != only)) continue;
                    float d = Vector2.Distance(m.image.transform.position, eye);
                    if (d < far && !SceneSingleton<TargetListSelector>.i.CheckExclusions(m.unit)) { far = d; best = m.unit; at = m.image.transform.position; }
                }
                return best;
            }
            // The 3D HUD keeps its markers in a list of its own, which this compiler can only reach by name.
            PhysicalHUDMarkerManager shown = PhysicalHUDMarkerManager.i;
            if (shown == null || shown.ActiveMarkerCount <= 0 || markers == null || asArray == null) return null;
            var now = (NativeArray<PhysicalHUDMarkerManager.MarkerData>)asArray.Invoke(markers.GetValue(shown, null), null);
            for (int i = 0; i < now.Length; i++)
            {
                PhysicalHUDMarkerManager.MarkerData m = now[i];
                float d = Vector2.Distance(m.screenPos, eye);
                Unit u;
                if (d >= far || !UnitRegistry.TryGetUnit(new PersistentID { Id = m.persistentId }, out u) || u == null || u.disabled || u == hud.aircraft || (only != null && u != only)) continue;
                if (hud.IsTargetSelected(u) || SceneSingleton<TargetListSelector>.i.CheckExclusions(u)) continue;
                far = d; best = u; at = m.screenPos;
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
                Vector2 at;
                Unit u = Closest(Eye, out far, out at);
                if (u == null) return true; // nothing marked there: the game has other ways to look
                __instance.SelectUnit(u);
                return false;
            }
        }
    }
}
