using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GamepadOverhaul
{
    // The game's own target filters, set in one go. They hold on the map and on the HUD.
    internal static class Filters
    {
        internal const string Everything = "ALL", AirDefences = "AIR DEFENCE";
        // Clockwise from the top. The two that are needed in a hurry are straight up and straight down.
        internal static readonly string[] Names = { Everything, AirDefences, "VEHICLES", "AIRCRAFT", "BUILDINGS", "SHIPS" };

        // The game's own picture for it, from its panels beside the map. Null where it has none.
        internal static Sprite Icon(string name)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            if (name == AirDefences)
            {
                TargetListSelector_ToggleButton b = t == null ? null : t.toggleVehicleTypesItems.FirstOrDefault(x => x.listDefinitions.OfType<VehicleDefinition>().Any(d => d.vehicleType == VehicleType.R_SAM));
                return b == null ? null : b.GetComponentsInChildren<UnityEngine.UI.Image>(true).Select(i => i.sprite).FirstOrDefault(s => s != null && s.name.StartsWith("hudIcon"));
            }
            string picture = name == "VEHICLES" ? "tankIcon" : name == "AIRCRAFT" ? "aircraftIcon" : name == "BUILDINGS" ? "buildingIcon" : name == "SHIPS" ? "shipIcon" : null;
            HUDOptions hud = SceneSingleton<HUDOptions>.i;
            return picture == null || hud == null ? null : hud.GetComponentsInChildren<UnityEngine.UI.Image>(true).Select(i => i.sprite).FirstOrDefault(s => s != null && s.name == picture);
        }

        private sealed class Plan { internal readonly Dictionary<TargetListSelector_ToggleButton, bool> On = new Dictionary<TargetListSelector_ToggleButton, bool>(); }

        private static Plan Make(string name)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            Plan p = new Plan();
            bool all = name == Everything;
            Type want = name == "AIRCRAFT" ? typeof(AircraftDefinition) : name == "SHIPS" ? typeof(ShipDefinition) : name == "BUILDINGS" ? typeof(BuildingDefinition) : typeof(VehicleDefinition);
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems) p.On[b] = all || !b.sameFaction;
            foreach (TargetListSelector_ToggleButton b in t.toggleUnitTypesItems) p.On[b] = all || b.listUnitTypes.Any(d => d != null && d.GetType() == want);
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems)
                p.On[b] = name != AirDefences || b.listDefinitions.OfType<VehicleDefinition>().Any(d => AirDefence(d.vehicleType));
            return p;
        }
        // The Hexhound SAM is a UGV to the game, and its button takes all of those or none, so the other UGVs come along.
        // Emplacements and radar stations are buildings. Those stay out: every hangar would come with them.
        private static bool AirDefence(VehicleType v) { return v == VehicleType.UGV || v == VehicleType.AAA || v == VehicleType.IR_SAM || v == VehicleType.R_SAM || v == VehicleType.RDR; }

        // The same question the game asks of its buttons, asked of a set that is not in force yet.
        private static bool Hides(Plan p, Unit u)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            FactionMode m = DynamicMap.GetFactionMode(u.NetworkHQ, false);
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems) if (((int)m == 2 && b.sameFaction || (int)m == 4 && !b.sameFaction) && Off(p, b)) return true;
            Type type = u.definition.GetType();
            foreach (TargetListSelector_ToggleButton b in t.toggleUnitTypesItems) if (Off(p, b) && b.listUnitTypes.Any(d => d != null && d.GetType() == type)) return true;
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems) if (Off(p, b) && b.listDefinitions.Contains(u.definition)) return true;
            return false;
        }
        private static bool Off(Plan p, TargetListSelector_ToggleButton b) { bool on; return p.On.TryGetValue(b, out on) && !on; }

        // How many of the targets there are now the game would let go of.
        internal static int Drops(string name)
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft == null) return 0;
            Plan p = Make(name);
            return hud.TargetList.Count(u => u != null && Hides(p, u));
        }

        internal static void Apply(string name)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            if (t.toggleFollowHUD.status) t.toggleFollowHUD.Set(false);
            foreach (KeyValuePair<TargetListSelector_ToggleButton, bool> b in Make(name).On) if (b.Key.status != b.Value) b.Key.Set(b.Value);
            if (t.toggleLaser.status) t.toggleLaser.Set(false);
            checkAt = 0f;
        }

        // The last filter there was, also one put together with the buttons beside the map: how each button stood.
        private static TargetListSelector lastOf;
        private static readonly List<bool> last = new List<bool>();
        private static bool lastLaser, lastFollow;
        private static IEnumerable<TargetListSelector_ToggleButton> Buttons(TargetListSelector t) { return t.toggleFactionItems.Concat(t.toggleUnitTypesItems).Concat(t.toggleVehicleTypesItems); }
        private static void Remember(TargetListSelector t)
        {
            lastOf = t; lastLaser = t.toggleLaser.status; lastFollow = t.toggleFollowHUD.status;
            last.Clear();
            last.AddRange(Buttons(t).Select(b => b.status));
        }

        // From a filter to everything, and from everything back to that filter.
        internal static void Flip()
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            if (t == null) return;
            checkAt = 0f;
            if (Current() != null) { Apply(Everything); return; }
            if (lastOf != t || last.Count != Buttons(t).Count()) return;
            if (lastFollow) t.toggleFollowHUD.Set(true); // the game sets the others itself, for the HUD mode there is now
            else
            {
                int i = 0;
                foreach (TargetListSelector_ToggleButton b in Buttons(t)) { bool on = last[i++]; if (b.status != on) b.Set(on); }
            }
            if (t.toggleLaser.status != lastLaser) t.toggleLaser.Set(lastLaser);
            checkAt = 0f;
        }

        // What is in force now, also when it was set with the mouse. Null when nothing is hidden.
        private static float checkAt;
        private static string now;
        internal static string Current()
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            if (t == null || t.toggleVehicleTypesItems.Count == 0) return null;
            if (Time.unscaledTime < checkAt) return now;
            checkAt = Time.unscaledTime + 0.3f;
            now = null;
            bool all = Buttons(t).All(b => b.status);
            if (all && !t.toggleLaser.status) return null;
            Remember(t);
            if (t.toggleFollowHUD.status) return now = "HUD MODE";
            if (t.toggleLaser.status) return now = all ? "LASED ONLY" : "CUSTOM";
            foreach (string n in Names) if (n != Everything && Make(n).On.All(b => b.Key.status == b.Value)) return now = n;
            return now = "CUSTOM";
        }
    }
}
