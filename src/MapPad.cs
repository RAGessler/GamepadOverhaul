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
        internal static UnitMapIcon Under;     // the unit X would take
        internal static AirbaseMapIcon Field;  // or the airfield, while there is no aircraft
        internal static int Slice = -1;        // of the filter wheel
        internal static int Dropped;           // targets the slice would cost

        private static readonly FieldInfo offset = AccessTools.Field(typeof(DynamicMap), "positionOffset"), lookup = AccessTools.Field(typeof(DynamicMap), "iconLookup");
        private static Dictionary<Unit, UnitMapIcon> Icons { get { return (Dictionary<Unit, UnitMapIcon>)lookup.GetValue(Map); } }
        private static readonly Press left = new Press();
        private static readonly Repeat right = new Repeat();
        private static bool wasOpen, mouse, moved, hid;
        private static int opened;
        private static float mouseWay;
        private static Unit held;              // the map stays on this one until the stick moves
        private static bool centreNew;
        private static readonly List<Unit> round = new List<Unit>();
        private static int at = -1;
        private static float roundUntil;

        private static DynamicMap Map { get { return SceneSingleton<DynamicMap>.i; } }
        internal static bool Active { get { return Mode != State.Off; } }
        internal static Vector3 Centre { get { RectTransform r = Map.mapBackground.rectTransform; return r.TransformPoint(r.rect.center); } }
        // Where the game's map code takes the mouse to be.
        internal static Vector3 Pointer() { return Active && Map != null ? Centre : Input.mousePosition; }

        internal static void Leave()
        {
            Mode = State.Off;
            Under = null; Field = null; held = null; Slice = -1;
            Panels.Close();
            if (hid) { hid = false; CursorManager.ForceHidden(false); }
        }

        internal static void Tick()
        {
            bool open = Plugin.MapOn.Value && Pad.Ready && Map != null && DynamicMap.mapMaximized && (int)GameManager.gameState != 3;
            if (open && !wasOpen)
            {
                mouse = !Pad.LastUsed;
                opened = Time.frameCount; mouseWay = 0f; moved = false; held = null; goTo = null; round.Clear(); at = -1; centreNew = true;
                Pad.Bindings();
                left.Drop();
            }
            wasOpen = open;
            if (!open || Screens.Busy) { if (Active) Leave(); Pad.Block(false, false); left.Tick(Pad.Left.Held, Time.unscaledTime, 0.3f); return; }

            // Whichever hand was last on the map has it.
            Mouse m = ReInput.controllers.Mouse;
            mouseWay = Mathf.Max(0f, mouseWay - 60f * Time.unscaledDeltaTime);
            if (m != null) mouseWay += Mathf.Abs(m.GetAxisRaw(0)) + Mathf.Abs(m.GetAxisRaw(1));
            if (!mouse && Time.frameCount > opened + 10 && (mouseWay > 25f || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))) mouse = true;
            else if (mouse && (Pad.Look.magnitude > 0.4f || Pad.Left.Down || Pad.Right.Down || Pad.Above.Down || Pad.Below.Down || Pad.Panels.Down || (Pad.Select.Down && Pad.LastUsed))) { mouse = false; mouseWay = 0f; }
            if (mouse) { if (Active) Leave(); Pad.Block(false, false); left.Tick(Pad.Left.Held, Time.unscaledTime, 0.3f); return; }

            if (Mode == State.Off) Mode = State.Map;
            // The game does not fire while a cursor shows, if the player has set it so. There is none to click with now.
            if (!hid) { hid = true; CursorManager.ForceHidden(true); }

            left.Tick(Pad.Left.Held, Time.unscaledTime, 0.3f);
            if (Mode == State.Panels)
            {
                left.Drop();
                if (Pad.Panels.Down || Pad.Cancel.Down || !Panels.Tick()) { Panels.Close(); Mode = State.Map; }
            }
            else
            {
                if (Pad.Panels.Down && Mode == State.Map && Panels.Open()) { Mode = State.Panels; Under = null; }
                else if (left.HoldBegan) { Mode = State.Wheel; Slice = -1; }
                if (Mode == State.Wheel) Wheel();
                else if (Mode == State.Map) Move();
            }
            Pad.Block(true, Mode == State.Panels);
        }

        private static void Wheel()
        {
            int s = Logic.Slice(Pad.Look.x, Pad.Look.y, Filters.Names.Length, 0.45f);
            if (left.HoldEnded)
            {
                if (Slice >= 0) Filters.Apply(Filters.Names[Slice]);
                Slice = -1; Mode = State.Map; round.Clear();
                return;
            }
            // Letting go of the stick a moment before the button keeps the choice.
            if (s >= 0 && s != Slice) { Slice = s; Dropped = Filters.Drops(Filters.Names[s]); }
        }

        private static void Move()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float x = Pad.Look.x, y = Pad.Look.y;
            Logic.Curve(ref x, ref y, 0.15f);
            if (x != 0f || y != 0f)
            {
                moved = true; held = null; goTo = null; centreNew = false;
                MapIcon near = Field != null ? (MapIcon)Field : Under;
                float slow = near == null ? 1f : Logic.Slow(((Vector2)(near.transform.position - Centre)).magnitude, Screen.height * 0.06f, Plugin.MapSlow.Value);
                Shift(new Vector2(x, y) * (Screen.height * 0.9f * Plugin.MapSpeed.Value * slow * dt));
            }
            if (Pad.Above.Held || Pad.Below.Held)
            {
                float zoom = Map.GetZoomLevel() * Mathf.Exp((Pad.Above.Held ? 1.6f : -1.6f) * dt);
                Map.SetZoomLevel(Mathf.Clamp(zoom, 1f, 40f));
            }
            // The icons are in their place two frames after the map opens.
            if (centreNew && Time.frameCount > opened + 2)
            {
                centreNew = false;
                Unit u = Contacts.Top();
                if (u != null) { held = u; Contacts.Seen(u); }
            }
            int way = (left.Tapped ? -1 : 0) + (right.Fires(Pad.Right.Down, Pad.Right.Held, Time.unscaledTime) ? 1 : 0);
            if (way != 0) { if (Choosing) StepField(way); else Step(way); }

            Field = Choosing ? NearestField() : null;
            Under = Field != null ? null : Nearest();
            MapIcon on = Field != null ? (MapIcon)Field : Under;
            if (x == 0f && y == 0f && on != null && (held != null || goTo != null || moved))
            {
                Vector2 off = on.transform.position - Centre;
                if (off.magnitude > 0.5f) Shift(off * Mathf.Min(1f, (held != null || goTo != null ? 12f : 7f) * dt));
            }
        }

        // ---- airfields to start from, only while the player has no aircraft, as with the mouse ----

        private static AirbaseMapIcon goTo;
        private static readonly FieldInfo fields = AccessTools.Field(typeof(DynamicMap), "airbaseIconLookup"), home = AccessTools.Field(typeof(GameplayUI), "homeAirbase"), start = AccessTools.Field(typeof(GameplayUI), "selectAircraftButton");
        internal static bool Choosing { get { return Contacts.Plane == null && Map.HQ != null; } }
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
            float least = Screen.height * 0.06f;
            foreach (UnitMapIcon i in Icons.Values)
            {
                if (i == null) continue;
                Vector2 d = i.transform.position - centre;
                float far = d.magnitude;
                if (far >= Screen.height * 0.06f) continue;
                if (i == Under) far *= 0.75f;                 // no flicker between two
                if (!Contacts.Hostile(i.unit)) far *= 1.5f;   // the enemy first
                if (far < least && Pickable(i)) { least = far; best = i; }
            }
            return best;
        }

        // Round the enemies: new ones first, then the rest, the most dangerous first. The order holds while stepping.
        private static void Step(int way)
        {
            if (Time.unscaledTime > roundUntil || round.Count == 0)
            {
                round.Clear();
                round.AddRange(Contacts.Ranked().Select(c => c.Unit).Where(Listed));
                bool buildings = Filters.Current() == "BUILDINGS";
                round.AddRange(Icons.Keys.Where(u => Contacts.Hostile(u) && !(u is Missile) && !(u is PilotDismounted) && (buildings || !(u.definition is BuildingDefinition)) && !round.Contains(u) && Listed(u)).OrderByDescending(Contacts.Danger).ToList());
                at = held == null ? -1 : round.IndexOf(held);
                if (at < 0 && way < 0) at = 0;
            }
            roundUntil = Time.unscaledTime + 8f;
            for (int n = 0; n < round.Count; n++)
            {
                at = ((at + way) % round.Count + round.Count) % round.Count;
                if (!Listed(round[at])) continue;
                held = round[at]; moved = true; centreNew = false;
                Contacts.Seen(held);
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
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                MethodInfo real = AccessTools.PropertyGetter(typeof(Input), "mousePosition"), ours = AccessTools.Method(typeof(MapPad), "Pointer");
                foreach (CodeInstruction c in code)
                {
                    if (c.opcode == OpCodes.Call && Equals(c.operand, real)) c.operand = ours;
                    yield return c;
                }
            }
        }

        // X takes the unit that is marked, not whatever else is near.
        [HarmonyPatch(typeof(DynamicMap), "SelectFromMap")]
        private static class SelectPatch
        {
            private static bool Prefix()
            {
                if (!Active) return true;
                if (Mode == State.Map && Field != null) TakeField();
                else if (Mode == State.Map && Under != null) Under.ClickIcon(MapIcon.ClickSource.Controller);
                return false;
            }
        }

        // Letting go of the button on the map would also pick from the HUD behind it.
        [HarmonyPatch(typeof(CombatHUD), "TargetSelect")]
        private static class HudPatch { private static bool Prefix() { return !Active; } }
    }
}
