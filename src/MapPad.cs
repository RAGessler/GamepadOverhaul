using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Rewired;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GamepadOverhaul
{
    // The big map on a gamepad: a crosshair in the middle and the map moving under it.
    internal static class MapPad
    {
        internal enum State { Off, Map, Wheel, Panels }
        internal static State Mode;
        internal static UnitMapIcon Under;     // the marked unit
        internal static AirbaseMapIcon Field;  // or the airfield, while there is no aircraft

        private static readonly FieldInfo offset = AccessTools.Field(typeof(DynamicMap), "positionOffset"), lookup = AccessTools.Field(typeof(DynamicMap), "iconLookup");
        private static Dictionary<Unit, UnitMapIcon> Icons { get { return (Dictionary<Unit, UnitMapIcon>)lookup.GetValue(Map); } }
        private static readonly Press wheel = new Press();
        private static readonly Repeat right = new Repeat(), before = new Repeat(), closer = new Repeat(), further = new Repeat();
        private static float zoomTo;           // on the way to this zoom, 0 when there
        private static bool wasOpen, moved;
        private static readonly Hand hand = new Hand();
        private static Unit held;              // the map stays on this one until the stick moves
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
            Under = null; Field = null; held = null; FilterWheel.Clear();
            Panels.Close();
            if (GameManager.eventSystem != null) GameManager.eventSystem.sendNavigationEvents = PlayerSettings.controllerMenuNavigation;
        }
        // The game goes through its buttons by itself as well, and presses the one it has selected, such as the last one
        // clicked. A press beside the map counted twice then: the page opened, and closed when the button was let go.
        private static void Quiet()
        {
            EventSystem e = EventSystem.current;
            if (e == null) return;
            e.sendNavigationEvents = false;
            GameObject on = e.currentSelectedGameObject;
            if (on != null && on.GetComponent<TMPro.TMP_InputField>() == null && on.GetComponent<UnityEngine.UI.InputField>() == null) e.SetSelectedGameObject(null);
        }

        internal static void Tick()
        {
            bool open = Plugin.MapOn.Value && Pad.Ready && Map != null && DynamicMap.mapMaximized && (int)GameManager.gameState != 3;
            if (open && !wasOpen)
            {
                hand.Start(!Pad.LastUsed);
                moved = false; held = null; goTo = null; zoomTo = 0f; round.Clear(); at = -1;
                Pad.Bindings();
                wheel.Drop();
            }
            wasOpen = open;
            if (!open || Screens.Busy) { if (Active) Leave(); Pad.Block(false, false); wheel.Tick(Pad.MapFilter.Held, Time.unscaledTime, Pad.HoldTime); return; }

            hand.Tick(Pad.Look.magnitude > 0.4f || Pad.MapFilter.Down || Pad.Before.Down || Pad.Next.Down || Pad.ZoomIn.Down || Pad.ZoomOut.Down || Pad.Panels.Down || (Mode == State.Panels && (Pad.Left.Down || Pad.Right.Down || Pad.Above.Down || Pad.Below.Down)) || ((Pad.Main.Down || Pad.Second.Down || Pad.Accept.Down) && Pad.LastUsed));
            if (hand.Mouse) { if (Active) Leave(); Pad.Block(false, false); wheel.Tick(Pad.MapFilter.Held, Time.unscaledTime, Pad.HoldTime); return; }

            Quiet();
            bool steady = Mode == State.Map, inside = Mode == State.Panels;
            if (Mode == State.Off) Mode = State.Map;

            wheel.Tick(Pad.MapFilter.Held, Time.unscaledTime, Pad.HoldTime);
            if (Mode == State.Panels)
            {
                wheel.Drop();
                if (Pad.Panels.Down || Pad.Back.Down || (Pad.Cancel.Down && !Pad.Cancel.Same(Pad.Accept)) || !Panels.Tick()) { Panels.Close(); Mode = State.Map; }
            }
            else
            {
                if (Pad.Panels.Down && Mode == State.Map && Panels.Open()) { Mode = State.Panels; Under = null; }
                else if (wheel.HoldBegan) { Mode = State.Wheel; FilterWheel.Clear(); }
                if (Mode == State.Wheel) Wheel();
                else if (Mode == State.Map) { Move(); if (Pad.Main.Down && Under != null) Take(Under); }
            }
            Second(steady, inside);
            Pad.Block(true, Mode == State.Panels);
        }

        // ---- the second button: selecting airfields and units of the own side, sending those units somewhere, which is a
        // right click on the mouse, and halting them, which is a key ----

        private static readonly Press send = new Press();
        private static bool go;
        // The units the game would send on a right click. It only asks the first one selected, see Second.
        internal static bool Commands
        {
            get
            {
                return Plugin.OrdersOn.Value && Map != null && Map.selectedIcons.Any(Ours);
            }
        }
        private static bool Ours(MapIcon icon)
        {
            UnitMapIcon i = icon as UnitMapIcon;
            return i != null && i.unit != null && !i.unit.disabled && i.unit is ICommandable && DynamicMap.GetFactionMode(i.unit.NetworkHQ, false) == FactionMode.Friendly;
        }
        // What the second button would select: the marked airfield, or the marked unit if it is one that takes orders.
        // With units selected already it sends them, so then only what is right under the crosshair.
        internal static MapIcon Takes
        {
            get
            {
                MapIcon i = Field != null ? (MapIcon)Field : Under != null && Ours(Under) && !Map.selectedIcons.Contains(Under) ? Under : null;
                return i != null && Commands && ((Vector2)(i.transform.position - Centre)).magnitude > Screen.height * 0.02f ? null : i;
            }
        }
        // A button that has just pressed something in a menu or panel may still be down when the map comes back. It sends nobody.
        private static void Second(bool steady, bool inside)
        {
            go = false;
            send.Tick(Pad.Second.Held, Time.unscaledTime, Mathf.Max(0.4f, Pad.HoldTime));
            if (Mode != State.Map || inside) { send.Drop(); return; }
            MapIcon take = Takes;
            // Airfields also with the button that presses things in menus, which is another one on a Nintendo pad.
            bool menu = Field != null && take == Field && Pad.Accept.Down && !Pad.Accept.Same(Pad.Second);
            if (menu || !Commands)
            {
                if (take != null && (menu || Pad.Second.Down)) Take(take);
                send.Drop(); // letting go must not send what has just been selected
                return;
            }
            if (!steady) { send.Drop(); return; }
            // A tap, because holding it halts units.
            if (send.Tapped && take != null) { Take(take); return; }
            // No route of several points, which Shift seems to give on the mouse: it only draws one. The units go straight to the last.
            go = send.Tapped;
            if (go)
            {
                // The game sends nobody if the first one selected is a target. Which came first is no choice of the player's here.
                MapIcon first = Map.selectedIcons.First(Ours);
                if (Map.selectedIcons[0] != first) { Map.selectedIcons.Remove(first); Map.selectedIcons.Insert(0, first); }
            }
            if (send.HoldBegan) Map.ToggleHoldSelectedUnits();
        }
        internal static bool MouseDown(int button) { return Active ? button == 1 && go : Input.GetMouseButtonDown(button); }

        private static void Wheel()
        {
            if (wheel.HoldEnded) { FilterWheel.Set(); Mode = State.Map; round.Clear(); }
            else FilterWheel.Point();
        }

        // A tap where the filter wheel has the same button. Where a button is on its own, it acts at once and goes on while held.
        private static bool Fires(Pad.Key k, Repeat r) { return k.Same(Pad.MapFilter) ? wheel.Tapped : r.Fires(k.Down, k.Held, Time.unscaledTime); }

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
            // In steps, each one twice as close or as far, and it glides there.
            int step = (Fires(Pad.ZoomIn, closer) ? 1 : 0) - (Fires(Pad.ZoomOut, further) ? 1 : 0);
            if (step != 0) zoomTo = Mathf.Clamp((zoomTo > 0f ? zoomTo : Map.GetZoomLevel()) * (step > 0 ? 2f : 0.5f), 1f, 40f);
            if (zoomTo > 0f)
            {
                float zoom = Map.GetZoomLevel(), rest = Mathf.Log(zoomTo / zoom);
                bool there = Mathf.Abs(rest) < 0.005f;
                Map.SetZoomLevel(there ? zoomTo : zoom * Mathf.Exp(rest * (1f - Mathf.Exp(-14f * dt))));
                if (there) zoomTo = 0f;
            }
            int way = (Fires(Pad.Next, right) ? 1 : 0) - (Fires(Pad.Before, before) ? 1 : 0);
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
        internal static bool Picks { get { return Field != null && Takes == Field; } }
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

        private static void Take(MapIcon icon)
        {
            if (icon == Field) { TakeField(); return; }
            icon.ClickIcon(MapIcon.ClickSource.Controller);
            // The map stays where it is, for the next one beside it.
            held = null; moved = false;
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
                bool buildings = Filters.OnlyBuildings;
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
