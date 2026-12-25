using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace CouchPilot
{
    // The big map on a gamepad: a crosshair in the middle and the map moving under it.
    internal static class MapPad
    {
        internal enum State { Off, Map, Wheel, Panels }
        internal static State Mode;
        internal static UnitMapIcon Under;     // the unit the select button would take
        internal static AirbaseMapIcon Field;  // or the airfield, while there is no aircraft

        private static readonly FieldInfo offset = AccessTools.Field(typeof(DynamicMap), "positionOffset"), lookup = AccessTools.Field(typeof(DynamicMap), "iconLookup");
        private static Dictionary<Unit, UnitMapIcon> Icons { get { return (Dictionary<Unit, UnitMapIcon>)lookup.GetValue(Map); } }
        private static readonly Press left = new Press();
        private static readonly Repeat right = new Repeat(), before = new Repeat();
        private static bool wasOpen, moved, hid;
        private static readonly Hand hand = new Hand();
        private static Unit held;              // the map stays on this one until the stick moves
        private static readonly List<Unit> round = new List<Unit>();
        private static int at = -1;
        private static float roundUntil;

        private static DynamicMap Map { get { return SceneSingleton<DynamicMap>.i; } }
        internal static bool Active { get { return Mode != State.Off; } }
        internal static Vector3 Centre { get { RectTransform r = Map.mapBackground.rectTransform; return r.TransformPoint(r.rect.center); } }
        // Where the game's map code takes the mouse to be.
        internal static Vector3 Pointer() { return (Active || restoring) && Map != null ? Centre : Input.mousePosition; }

        internal static void Leave()
        {
            Mode = State.Off;
            Under = null; Field = null; held = null; FilterWheel.Clear();
            Panels.Close();
            if (hid) { hid = false; CursorManager.ForceHidden(false); }
        }

        internal static void Tick()
        {
            bool open = Plugin.MapOn.Value && Pad.Ready && Map != null && DynamicMap.mapMaximized && (int)GameManager.gameState != 3;
            if (open && !wasOpen)
            {
                hand.Start(!Pad.LastUsed);
                moved = false; held = null; goTo = null; round.Clear(); at = -1;
                Pad.Bindings();
                left.Drop();
            }
            wasOpen = open;
            if (!open || Screens.Busy) { if (Active) Leave(); Pad.Block(false, false); left.Tick(Pad.Filter.Held, Time.unscaledTime, 0.3f); return; }

            hand.Tick(Pad.Look.magnitude > 0.4f || Pad.Filter.Down || Pad.Before.Down || Pad.Next.Down || Pad.ZoomIn.Down || Pad.ZoomOut.Down || Pad.Panels.Down || (Mode == State.Panels && (Pad.Left.Down || Pad.Right.Down || Pad.Above.Down || Pad.Below.Down)) || ((Pad.Main.Down || Pad.Second.Down) && Pad.LastUsed));
            if (hand.Mouse) { if (Active) Leave(); Pad.Block(false, false); left.Tick(Pad.Filter.Held, Time.unscaledTime, 0.3f); return; }

            if (Mode == State.Off) Mode = State.Map;
            // The game does not fire while a cursor shows, if the player has set it so. There is none to click with now.
            if (!hid) { hid = true; CursorManager.ForceHidden(true); }

            left.Tick(Pad.Filter.Held, Time.unscaledTime, 0.3f);
            if (Mode == State.Panels)
            {
                left.Drop();
                if (Pad.Panels.Down || Pad.B.Down || Pad.Cancel.Down || !Panels.Tick()) { Panels.Close(); Mode = State.Map; }
            }
            else
            {
                if (Pad.Panels.Down && Mode == State.Map && Panels.Open()) { Mode = State.Panels; Under = null; }
                else if (left.HoldBegan) { Mode = State.Wheel; FilterWheel.Clear(); }
                if (Mode == State.Wheel) Wheel();
                else if (Mode == State.Map) { Move(); if (Pad.Main.Down) Take(); }
            }
            Orders();
            Pad.Block(true, Mode == State.Panels);
        }

        // ---- sending units somewhere, which is a right click on the mouse, and halting them, which is a key ----

        private static readonly Press send = new Press();
        private static bool go;
        // The same question the game asks before it listens to a right click.
        internal static bool Commands
        {
            get
            {
                if (!Plugin.OrdersOn.Value || Map == null || Map.selectedIcons.Count == 0) return false;
                UnitMapIcon i = Map.selectedIcons[0] as UnitMapIcon;
                return i != null && i.unit is ICommandable && DynamicMap.GetFactionMode(i.unit.NetworkHQ, false) == FactionMode.Friendly;
            }
        }
        private static void Orders()
        {
            go = false;
            send.Tick(Pad.Second.Held, Time.unscaledTime, 0.4f);
            if (Mode != State.Map || !Commands) { send.Drop(); return; }
            // No route of several points, which Shift seems to give on the mouse: it only draws one. The units go straight to the last.
            go = send.Tapped;
            if (send.HoldBegan) Map.ToggleHoldSelectedUnits();
        }
        internal static bool MouseDown(int button) { return Active ? button == 1 && go : Input.GetMouseButtonDown(button); }

        private static void Wheel()
        {
            if (left.HoldEnded) { FilterWheel.Set(); Mode = State.Map; round.Clear(); }
            else FilterWheel.Point();
        }

        private static void Move()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float x = Pad.Look.x, y = Pad.Look.y;
            Logic.Curve(ref x, ref y, 0.15f);
            if (x != 0f || y != 0f)
            {
                moved = true; held = null; goTo = null;
                MapIcon near = Field != null ? (MapIcon)Field : Under;
                float slow = near == null ? 1f : Logic.Slow(((Vector2)(near.transform.position - Centre)).magnitude, Screen.height * 0.06f, Plugin.MapSlow.Value);
                Shift(new Vector2(x, y) * (Screen.height * 0.9f * Plugin.MapSpeed.Value * slow * dt));
            }
            if (Pad.ZoomIn.Held || Pad.ZoomOut.Held)
            {
                float zoom = Map.GetZoomLevel() * Mathf.Exp((Pad.ZoomIn.Held ? 1.6f : -1.6f) * dt);
                Map.SetZoomLevel(Mathf.Clamp(zoom, 1f, 40f));
            }
            // Back is a tap where the wheel has the same button, and goes on while held where it has one of its own.
            bool back = Pad.Before.Same(Pad.Filter) ? left.Tapped : before.Fires(Pad.Before.Down, Pad.Before.Held, Time.unscaledTime);
            int way = (back ? -1 : 0) + (right.Fires(Pad.Next.Down, Pad.Next.Held, Time.unscaledTime) ? 1 : 0);
            if (way != 0) { if (Choosing) StepField(way); else Step(way); }

            Field = Choosing ? NearestField() : null;
            Under = Field != null ? null : Nearest();
            MapIcon on = Field != null ? (MapIcon)Field : Under;
            // No pull while choosing where to send units: that is a place, not a unit.
            if (x == 0f && y == 0f && on != null && (held != null || goTo != null || (moved && !Commands)))
            {
                Vector2 off = on.transform.position - Centre;
                bool going = held != null || goTo != null;
                // Gone to one with the D-pad, it goes all the way. Let go beside one, it is only drawn there from close by.
                float pull = going ? 12f : off.magnitude < Screen.height * 0.06f * Plugin.MapSnap.Value ? 7f * Plugin.MapSnap.Value : 0f;
                if (off.magnitude > 0.5f) Shift(off * Mathf.Min(1f, pull * dt));
            }
        }

        // ---- airfields to start from, only while the player has no aircraft, as with the mouse ----

        private static AirbaseMapIcon goTo;
        private static readonly FieldInfo fields = AccessTools.Field(typeof(DynamicMap), "airbaseIconLookup"), home = AccessTools.Field(typeof(GameplayUI), "homeAirbase"), start = AccessTools.Field(typeof(GameplayUI), "selectAircraftButton");
        internal static bool Choosing { get { return Units.Plane == null && Map.HQ != null; } }
        internal static bool Chosen(AirbaseMapIcon i)
        {
            UnityEngine.UI.Button b = start.GetValue(SceneSingleton<GameplayUI>.i) as UnityEngine.UI.Button;
            return i != null && b != null && b.gameObject.activeInHierarchy && home.GetValue(SceneSingleton<GameplayUI>.i) as Airbase == i.airbase;
        }
        internal static bool Usable(AirbaseMapIcon i) { return i.airbase != null && !i.airbase.disabled && i.airbase.CurrentHQ == Map.HQ && i.airbase.AnyHangarsAvailable(); }
        private static List<AirbaseMapIcon> Airfields()
        {
            return ((Dictionary<Airbase, AirbaseMapIcon>)fields.GetValue(Map)).Values.Where(i => i != null && i.gameObject.activeInHierarchy && Usable(i)).ToList();
        }
        private static AirbaseMapIcon NearestField()
        {
            if (goTo != null && goTo.gameObject.activeInHierarchy) return goTo;
            goTo = null;
            Vector2 c = Centre;
            return Airfields().Where(i => ((Vector2)i.transform.position - c).magnitude < Screen.height * 0.06f).OrderBy(i => ((Vector2)i.transform.position - c).sqrMagnitude).FirstOrDefault();
        }
        private static void StepField(int way)
        {
            List<AirbaseMapIcon> all = Airfields().OrderBy(i => i.airbase.SavedAirbase.DisplayName).ToList();
            if (all.Count == 0) return;
            int n = all.IndexOf(goTo != null ? goTo : Field);
            goTo = all[((n < 0 ? (way > 0 ? 0 : -1) : n + way) + all.Count) % all.Count];
            moved = true;
        }
        private static void TakeField()
        {
            if (Chosen(Field)) SceneSingleton<GameplayUI>.i.SelectAircraft(); // the button below the map
            else { goTo = Field; Field.ClickIcon(MapIcon.ClickSource.Controller); }
        }

        private static void Take()
        {
            if (Mode == State.Map && Field != null) TakeField();
            else if (Mode == State.Map && Under != null)
            {
                Under.ClickIcon(MapIcon.ClickSource.Controller);
                // The map stays where it is, for the next one beside it.
                held = null; moved = false;
            }
        }

        // Moves the view by so many pixels on the screen.
        private static void Shift(Vector2 pixels)
        {
            float unit = Map.mapBackground.transform.lossyScale.x * Map.GetZoomLevel();
            if (unit > 0f) offset.SetValue(Map, (Vector2)offset.GetValue(Map) + pixels / unit);
        }

        private static bool Pickable(UnitMapIcon i)
        {
            return i != null && i.gameObject.activeInHierarchy && i.iconImage != null && i.unit != null && !i.unit.disabled
                && i.unit != SceneSingleton<CombatHUD>.i.aircraft && !SceneSingleton<TargetListSelector>.i.CheckExclusions(i.unit);
        }

        private static UnitMapIcon Nearest()
        {
            UnitMapIcon best;
            if (held != null)
            {
                if (Icons.TryGetValue(held, out best) && Pickable(best)) return best;
                held = null;
            }
            best = null;
            Vector3 centre = Centre;
            float least = float.MaxValue, circle = Screen.height * 0.06f;
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            foreach (UnitMapIcon i in Icons.Values)
            {
                if (i == null) continue;
                Vector2 d = i.transform.position - centre;
                float far = d.magnitude;
                if (far >= circle) continue;
                if (i == Under) far *= 0.75f;                 // no flicker between two
                if (!Units.Hostile(i.unit)) far *= 1.5f;      // the enemy first
                if (hud.IsTargetSelected(i.unit)) far += circle * 4f; // what is not a target yet comes first, so a group can be taken one by one
                if (far < least && Pickable(i)) { least = far; best = i; }
            }
            return best;
        }

        // Round the enemies, the nearest first. The order holds while stepping.
        private static void Step(int way)
        {
            if (Time.unscaledTime > roundUntil || round.Count == 0)
            {
                round.Clear();
                bool buildings = Filters.Current() == "BUILDINGS";
                round.AddRange(Icons.Keys.Where(u => Units.Hostile(u) && !(u is Missile) && !(u is PilotDismounted) && (buildings || !(u.definition is BuildingDefinition)) && Listed(u)).OrderBy(Units.Metres).ToList());
                at = held == null ? -1 : round.IndexOf(held);
                if (at < 0 && way < 0) at = 0;
            }
            roundUntil = Time.unscaledTime + 8f;
            for (int n = 0; n < round.Count; n++)
            {
                at = ((at + way) % round.Count + round.Count) % round.Count;
                if (!Listed(round[at])) continue;
                held = round[at]; moved = true;
                return;
            }
        }
        private static bool Listed(Unit u) { UnitMapIcon i; return u != null && Icons.TryGetValue(u, out i) && Pickable(i); }

        // ---- the game's side of it ----

        [HarmonyPatch]
        private static class PointerPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (string s in new[] { "GetCursorCoordinates", "IsCursorInMapRectangle", "MapControls", "SelectFromMap", "SetZoomLevel" }) yield return AccessTools.Method(typeof(DynamicMap), s);
                yield return AccessTools.Method(typeof(GridLabels), "UpdateMinorGridLabels");
            }
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code, MethodBase __originalMethod)
            {
                MethodInfo click = AccessTools.Method(typeof(Input), "GetMouseButtonDown"), ourClick = AccessTools.Method(typeof(MapPad), "MouseDown");
                MethodInfo real = AccessTools.PropertyGetter(typeof(Input), "mousePosition"), ours = AccessTools.Method(typeof(MapPad), "Pointer");
                foreach (CodeInstruction c in code)
                {
                    if (c.opcode == OpCodes.Call && Equals(c.operand, real)) c.operand = ours;
                    else if (__originalMethod.Name == "MapControls" && c.opcode == OpCodes.Call && Equals(c.operand, click)) c.operand = ourClick;
                    yield return c;
                }
            }
        }

        // The game goes back to its own zoom whenever the map closes.
        private static float zoomed;
        private static DynamicMap zoomedOn;
        private static bool restoring;
        [HarmonyPatch(typeof(DynamicMap), "Minimize")]
        private static class ClosePatch
        {
            private static void Prefix(DynamicMap __instance)
            {
                if (!DynamicMap.mapMaximized || Units.Plane == null) return;
                zoomed = __instance.GetZoomLevel(); zoomedOn = __instance;
            }
        }
        [HarmonyPatch(typeof(DynamicMap), "Maximize")]
        private static class OpenPatch
        {
            private static void Prefix(out bool __state) { __state = !DynamicMap.mapMaximized; }
            private static void Postfix(DynamicMap __instance, bool __state)
            {
                // Not while choosing an airfield: that wants the whole map.
                if (!__state || !DynamicMap.mapMaximized || !Plugin.KeepZoom.Value || zoomedOn != __instance || Units.Plane == null) return;
                restoring = true;
                try { __instance.SetZoomLevel(zoomed); }
                finally { restoring = false; }
            }
        }

        // This mod takes the unit that is marked, not whatever else is near.
        [HarmonyPatch(typeof(DynamicMap), "SelectFromMap")]
        private static class SelectPatch
        {
            private static bool Prefix()
            {
                return !Active;
            }
        }

        // Letting go of the button on the map would also pick from the HUD behind it.
        [HarmonyPatch(typeof(CombatHUD), "TargetSelect")]
        private static class HudPatch { private static bool Prefix() { return !Active; } }
    }
}
