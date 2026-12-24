using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CouchPilot
{
    // The game's own target filters, set in one go. They hold on the map and on the HUD.
    internal static class Filters
    {
        internal const string Everything = "ALL", HudMode = "HUD MODE", Lased = "LASED ONLY";
        internal static readonly string[] Names = { Everything, "AIR DEFENCE", "ARMOUR", "AIRCRAFT", "SHIPS", "BUILDINGS", Lased, HudMode };

        private sealed class Plan { internal readonly Dictionary<TargetListSelector_ToggleButton, bool> On = new Dictionary<TargetListSelector_ToggleButton, bool>(); internal bool Laser; }

        private static Plan Make(string name)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            Plan p = new Plan { Laser = name == Lased };
            if (name == HudMode)
            {
                HUDOptions o = SceneSingleton<HUDOptions>.i;
                HUDOptions_Priorities s = o.listModes[(int)o.currentMode].settings;
                for (int i = 0; i < s.listCategories.Count; i++)
                {
                    if (i < 2) p.On[t.toggleFactionItems[i]] = s.listCategories[i].typePriority;
                    else if (i - 2 < t.toggleUnitTypesItems.Count) p.On[t.toggleUnitTypesItems[i - 2]] = s.listCategories[i].typePriority;
                }
                for (int i = 0; i < s.listVehicles.Count && i < t.toggleVehicleTypesItems.Count; i++) p.On[t.toggleVehicleTypesItems[i]] = s.listVehicles[i].typePriority;
                return p;
            }
            bool all = name == Everything || name == Lased;
            Type want = name == "AIRCRAFT" ? typeof(AircraftDefinition) : name == "SHIPS" ? typeof(ShipDefinition) : name == "BUILDINGS" ? typeof(BuildingDefinition) : typeof(VehicleDefinition);
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems) p.On[b] = all || !b.sameFaction;
            foreach (TargetListSelector_ToggleButton b in t.toggleUnitTypesItems) p.On[b] = all || b.listUnitTypes.Any(d => d != null && d.GetType() == want);
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems)
                p.On[b] = (name != "AIR DEFENCE" && name != "ARMOUR") || b.listDefinitions.OfType<VehicleDefinition>().Any(d => name == "ARMOUR" ? Armour(d.vehicleType) : AirDefence(d.vehicleType));
            return p;
        }
        private static bool AirDefence(VehicleType v) { return v == VehicleType.AAA || v == VehicleType.IR_SAM || v == VehicleType.R_SAM || v == VehicleType.RDR; }
        private static bool Armour(VehicleType v) { return v == VehicleType.AFV || v == VehicleType.MBT || v == VehicleType.LCV; }

        // The same question the game asks of its buttons, asked of a set that is not in force yet.
        private static bool Hides(Plan p, Unit u)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            FactionMode m = DynamicMap.GetFactionMode(u.NetworkHQ, false);
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems) if (((int)m == 2 && b.sameFaction || (int)m == 4 && !b.sameFaction) && Off(p, b)) return true;
            Type type = u.definition.GetType();
            foreach (TargetListSelector_ToggleButton b in t.toggleUnitTypesItems) if (Off(p, b) && b.listUnitTypes.Any(d => d != null && d.GetType() == type)) return true;
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems) if (Off(p, b) && b.listDefinitions.Contains(u.definition)) return true;
            FactionHQ hq = SceneSingleton<DynamicMap>.i.HQ;
            return p.Laser && hq != null && !hq.IsTargetLased(u);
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
            if (name == HudMode) { t.toggleLaser.Set(false); t.toggleFollowHUD.Set(true); }
            else
            {
                if (t.toggleFollowHUD.status) t.toggleFollowHUD.Set(false);
                Plan p = Make(name);
                foreach (KeyValuePair<TargetListSelector_ToggleButton, bool> b in p.On) if (b.Key.status != b.Value) b.Key.Set(b.Value);
                if (t.toggleLaser.status != p.Laser) t.toggleLaser.Set(p.Laser);
            }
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
            if (!t.toggleLaser.status && t.toggleFactionItems.Concat(t.toggleUnitTypesItems).Concat(t.toggleVehicleTypesItems).All(b => b.status)) return null;
            if (t.toggleFollowHUD.status) return now = HudMode;
            foreach (string n in Names)
            {
                if (n == HudMode || n == Everything) continue;
                Plan p = Make(n);
                if (p.Laser == t.toggleLaser.status && p.On.All(b => b.Key.status == b.Value)) return now = n;
            }
            return now = "CUSTOM";
        }
    }
}
