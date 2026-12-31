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

        // One place on the wheel: a name and the buttons of the game that are on. No kind of vehicle named: all of them.
        internal sealed class Preset
        {
            internal string Name;
            internal int Slot = -1;                     // which of the settings it is, none for everything
            internal string Icon;                       // the player's choice: Auto, Name or one of the pictures
            internal string[] On;                       // null: everything
            internal bool Has(string button) { return On == null || Array.IndexOf(On, button) >= 0; }
        }
        // Clockwise from the top. The first is always everything, so there is a way out of any filter.
        // The Hexhound SAM is a UGV to the game, and its button takes all of those or none, so the other UGVs come along.
        // Emplacements and radar stations are buildings. Those stay out: every hangar would come with them.
        internal static readonly string[] Usual =
        {
            AirDefences + ": ENEMY, GND, UGV, AAA, IR SAM, R SAM, RDR", "VEHICLES: ENEMY, GND", "AIRCRAFT: ENEMY, AIR", "BUILDINGS: ENEMY, BLD", "SHIPS: ENEMY, SHP"
        };
        internal static int Places { get { return Usual.Length + Most; } }
        internal static Preset At(int slot) { return Wheel.FirstOrDefault(p => p.Slot == slot && slot >= 0); }
        internal static readonly List<Preset> Wheel = new List<Preset>();
        internal static int Changes;                    // goes up when the wheel has to be drawn anew
        internal static void Load()
        {
            Wheel.Clear();
            Wheel.Add(new Preset { Name = Everything });
            for (int i = 0; i < Plugin.Presets.Length; i++)
            {
                string[] p = Logic.Read(Plugin.Presets[i].Value);
                bool more = i >= Usual.Length;          // the player's own, which need not be there
                if (more && p == null)
                {
                    if (Plugin.Presets[i].Value.Trim() != "") Plugin.Log.LogWarning("Filter wheel: cannot read \"" + Plugin.Presets[i].Value + "\", so it is left out");
                    continue;
                }
                if (p == null) { Plugin.Log.LogWarning("Filter wheel: cannot read \"" + Plugin.Presets[i].Value + "\", so the usual one is used"); p = Logic.Read(Usual[i]); }
                Wheel.Add(new Preset { Slot = i, Icon = Plugin.Icons[i].Value.Trim().ToLowerInvariant(), Name = p[0], On = p.Skip(1).ToArray() });
            }
            Changes++; checkAt = 0f;
        }

        private static string Label(TargetListSelector_ToggleButton b) { TMPro.TMP_Text t = b.GetComponentInChildren<TMPro.TMP_Text>(true); return t == null ? b.name.ToUpperInvariant() : Logic.Button(t.text); }

        // The game's own picture for it, the ones on its buttons beside the map. By name, because the main menu has the
        // pictures but not the buttons. Null where there is more than one thing.
        internal static Sprite Icon(Preset p)
        {
            if (p.On == null || p.Icon == ByName) return null;
            string own = Pictures.FirstOrDefault(x => Logic.Short0(x) == p.Icon);
            if (own != null) return Picture(own);
            string[] types = Logic.Types.Where(b => Logic.Lit(p.On, b)).ToArray(), kinds = Logic.Kinds.Where(b => Logic.Lit(p.On, b)).ToArray();
            if (types.Length != 1 || p.Has(Logic.Laser)) return null; // the picture would be the same as without the laser
            switch (types[0] != "GND" || kinds.Length == Logic.Kinds.Length ? types[0] : p.Name == AirDefences ? "R SAM" : kinds.Length == 1 ? kinds[0] : "")
            {
                case "GND": return Picture("tankIcon");
                case "AIR": return Picture("aircraftIcon");
                case "BLD": return Picture("buildingIcon");
                case "SHP": return Picture("shipIcon");
                case "LCV": case "UGV": return Picture("hudIcon_recon_friendly");
                case "TRUCK": return Picture("hudIcon_supply_friendly");
                case "AFV": return Picture("hudIcon_APC_tracked_friendly");
                case "MBT": return Picture("hudIcon_armor_friendly");
                case "ART": return Picture("hudIcon_art_friendly");
                case "AAA": return Picture("hudIcon_aaa_friendly");
                case "IR SAM": case "R SAM": return Picture("hudIcon_sam_friendly");
                case "RDR": return Picture("hudIcon_radar_friendly");
                default: return null;
            }
        }
        internal const string Auto = "auto", ByName = "name";
        // What the player can choose from, all of them the game's.
        internal static readonly string[] Pictures =
        {
            "aircraftIcon", "tankIcon", "buildingIcon", "shipIcon", "hudIcon_carrier_friendly", "airbaseIcon",
            "hudIcon_sam_friendly", "hudIcon_aaa_friendly", "hudIcon_radar_friendly", "hudIcon_armor_friendly", "hudIcon_APC_tracked_friendly", "hudIcon_IFV_tracked_friendly",
            "hudIcon_recon_friendly", "hudIcon_lightAT_friendly", "hudIcon_art_friendly", "hudIcon_MobileArt_friendly", "hudIcon_MobileMLRS_friendly", "hudIcon_tbm_friendly",
            "hudIcon_supply_friendly", "hudIcon_fuel_friendly", "hudIcon_ammo_friendly", "hudIcon_CEV_friendly", "hudIcon_firecontrol_friendly", "hudIcon_missile",
            "hudIcon_nuke", "hudIcon_parachute_friendly", "baseIcon", "jammingIcon", "hudIcon_APC_wheeled_friendly", "hudIcon_waypoint"
        };
        internal static string IconOf(int slot) { Preset p = Wheel.FirstOrDefault(x => x.Slot == slot); return p == null || (p.Icon != ByName && Pictures.All(x => Logic.Short0(x) != p.Icon)) ? Auto : p.Icon; }
        private static readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>();
        internal static Sprite Picture(string name)
        {
            Sprite s;
            if (pictures.TryGetValue(name, out s) && s != null) return s;
            return pictures[name] = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(x => x.name == name);
        }

        private sealed class Plan { internal bool Laser, Hud; internal readonly Dictionary<TargetListSelector_ToggleButton, bool> On = new Dictionary<TargetListSelector_ToggleButton, bool>(); }

        private static Plan Make(Preset of)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            Plan p = new Plan { Laser = of.On != null && of.Has(Logic.Laser), Hud = of.On != null && of.Has(Logic.Hud) };
            if (p.Hud)
            {
                // As the game does it: the sides and the types by the first list, the vehicles by the second.
                HUDOptions hud = SceneSingleton<HUDOptions>.i;
                HUDOptions_Priorities by = hud.listModes[(int)hud.currentMode].settings;
                for (int i = 0; i < by.listCategories.Count; i++) p.On[i < 2 ? t.toggleFactionItems[i] : t.toggleUnitTypesItems[i - 2]] = by.listCategories[i].typePriority;
                for (int i = 0; i < by.listVehicles.Count; i++) p.On[t.toggleVehicleTypesItems[i]] = by.listVehicles[i].typePriority;
                return p;
            }
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems.Concat(t.toggleUnitTypesItems)) p.On[b] = of.Has(Label(b));
            var others = new HashSet<string>(p.On.Keys.Select(Label)) { Logic.Laser };
            bool every = of.On == null || of.On.All(others.Contains);
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems) p.On[b] = every || of.Has(Label(b));
            return p;
        }

        // ---- changing them, in the settings ----

        internal const int Most = 2;                    // places the player can add
        internal static bool CanAdd { get { return Wheel.Count < Plugin.Presets.Length + 1; } }
        // Starts with every enemy there is, to take away from.
        internal static int Add()
        {
            for (int i = Usual.Length; i < Plugin.Presets.Length; i++)
                if (Wheel.All(p => p.Slot != i)) { Plugin.Presets[i].Value = Logic.Write(new[] { Logic.Sides[0] }.Concat(Logic.Types).ToArray(), Usual); return i; }
            return -1;
        }
        internal static bool Added(int slot) { return slot >= Usual.Length; }
        internal static void Change(int slot, string button)
        {
            Preset p = Wheel.FirstOrDefault(x => x.Slot == slot && slot >= 0);
            if (p != null) Plugin.Presets[slot].Value = Logic.Write(Logic.Toggle(p.On, button), Usual);
        }
        // Back to what it was, and one that was added goes.
        internal static void Reset(int slot) { if (slot < 0) return; Plugin.Icons[slot].Value = Auto; Plugin.Presets[slot].Value = (string)Plugin.Presets[slot].DefaultValue; }
        private static string[] On(IEnumerable<TargetListSelector_ToggleButton> of) { return of.Where(b => b.status).Select(Label).ToArray(); }

        // Whether it is buildings the player is after, however that was set.
        internal static bool OnlyBuildings
        {
            get
            {
                TargetListSelector t = SceneSingleton<TargetListSelector>.i;
                if (t == null) return false;
                string[] on = On(t.toggleUnitTypesItems);
                return on.Length == 1 && on[0] == "BLD";
            }
        }

        // The same question the game asks of its buttons, asked of a set that is not in force yet.
        private static bool Hides(Plan p, Unit u)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            FactionMode m = DynamicMap.GetFactionMode(u.NetworkHQ, false);
            foreach (TargetListSelector_ToggleButton b in t.toggleFactionItems) if (((int)m == 2 && b.sameFaction || (int)m == 4 && !b.sameFaction) && Off(p, b)) return true;
            FactionHQ ours = SceneSingleton<DynamicMap>.i.HQ;
            if (p.Laser && ours != null && !ours.IsTargetLased(u)) return true;
            Type type = u.definition.GetType();
            foreach (TargetListSelector_ToggleButton b in t.toggleUnitTypesItems) if (Off(p, b) && b.listUnitTypes.Any(d => d != null && d.GetType() == type)) return true;
            foreach (TargetListSelector_ToggleButton b in t.toggleVehicleTypesItems) if (Off(p, b) && b.listDefinitions.Contains(u.definition)) return true;
            return false;
        }
        private static bool Off(Plan p, TargetListSelector_ToggleButton b) { bool on; return p.On.TryGetValue(b, out on) && !on; }

        // How many of the targets there are now the game would let go of.
        internal static int Drops(Preset of)
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft == null) return 0;
            Plan p = Make(of);
            return hud.TargetList.Count(u => u != null && Hides(p, u));
        }

        // ---- from a button of their own ----

        // As the page with the wheel's filters calls them.
        internal static string Called(string button)
        {
            int type = Array.IndexOf(Logic.Types, button);
            return type >= 0 ? Page.TypeNames[type] : button == Logic.Laser ? "Lased Only" : button == Logic.Hud ? "Follow HUD" : button == Logic.Sides[0] ? "Enemy" : button == Logic.Sides[1] ? "Friendly" : button;
        }
        private static TargetListSelector_ToggleButton Find(string button)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            return t == null ? null : button == Logic.Laser ? t.toggleLaser : button == Logic.Hud ? t.toggleFollowHUD : Buttons(t).FirstOrDefault(b => Label(b) == button);
        }
        // What a click on it does.
        internal static void Toggle(string button)
        {
            TargetListSelector_ToggleButton b = Find(button);
            if (b != null) b.Toggle();
            checkAt = 0f;
        }
        // One of the wheel, or everything if that is what is in force.
        internal static void Switch(int slot)
        {
            Preset p = At(slot);
            if (p == null || SceneSingleton<TargetListSelector>.i == null) return;
            checkAt = 0f;
            Press(Current() != null && Place >= 0 && Wheel[Place] == p ? Wheel[0] : p);
        }
        // In flight nothing of the game's shows the filter, so it is said where the game says such things.
        internal static void Report(string button)
        {
            AircraftActionsReport r = SceneSingleton<AircraftActionsReport>.i;
            if (r == null || SceneSingleton<TargetListSelector>.i == null) return;
            checkAt = 0f;
            TargetListSelector_ToggleButton b = button == null ? null : Find(button);
            if (button != null && b == null) return;
            r.ReportText(b != null ? "Target filter " + Called(button) + " <b>" + (b.status ? "On" : "Off") + "</b>" : "Target filter set to <b>" + (Current() ?? Everything) + "</b>", 4f);
        }

        internal static void Apply(string name) { Press(Wheel.First(p => p.Name == name)); }
        internal static void Press(Preset of)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            Plan p = Make(of);
            if (p.Hud) t.toggleFollowHUD.Set(true);            // the game sets the others itself, now and whenever the mode changes
            else if (t.toggleFollowHUD.status) t.toggleFollowHUD.Set(false);
            if (!p.Hud) foreach (KeyValuePair<TargetListSelector_ToggleButton, bool> b in p.On) if (b.Key.status != b.Value) b.Key.Set(b.Value);
            if (t.toggleLaser.status != p.Laser) t.toggleLaser.Set(p.Laser);
            checkAt = 0f;
        }

        // The last filter there was, also one put together with the buttons beside the map: how each button stood.
        private static TargetListSelector lastOf;
        private static readonly List<bool> last = new List<bool>();
        private static bool lastLaser, lastFollow;
        private static IEnumerable<TargetListSelector_ToggleButton> Buttons(TargetListSelector t) { return t.toggleFactionItems.Concat(t.toggleUnitTypesItems).Concat(t.toggleVehicleTypesItems); }
        // A right click on one of these leaves only that one on, of the sides, the types or the vehicles. Lased Only and Follow HUD
        // are the same kind of button, but a right click only switches them on.
        internal static bool CanBeOnly(Component on)
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            TargetListSelector_ToggleButton b = on == null ? null : on.GetComponent<TargetListSelector_ToggleButton>();
            return t != null && b != null && Buttons(t).Contains(b);
        }
        // The same on the vehicle and building types of the HUD Options panel, which are about symbols, not targets.
        internal static bool CanBeOnlyType(Component on)
        {
            HUDOptions h = SceneSingleton<HUDOptions>.i;
            HUDOptions_ToggleButton b = on == null ? null : on.GetComponent<HUDOptions_ToggleButton>();
            return h != null && b != null && b.listDefinitions.Count > 0 && (h.listVehicleTypes.Contains(b) || h.listBuildingTypes.Contains(b));
        }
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
        internal const string Custom = "CUSTOM";
        internal static int Place;                      // where that is on the wheel, -1 when it is not
        private static float checkAt;
        private static string now;
        internal static string Current()
        {
            TargetListSelector t = SceneSingleton<TargetListSelector>.i;
            if (t == null || t.toggleVehicleTypesItems.Count == 0) return null;
            if (Time.unscaledTime < checkAt) return now;
            checkAt = Time.unscaledTime + 0.3f;
            now = null; Place = 0;
            bool all = Buttons(t).All(b => b.status);
            bool laser = t.toggleLaser.status, follow = t.toggleFollowHUD.status;
            if (all && !laser && !follow) return null;
            Remember(t);
            Place = -1;
            for (int i = 1; i < Wheel.Count; i++)
            {
                Plan p = Make(Wheel[i]);
                if (p.Laser == laser && p.Hud == follow && (follow || p.On.All(b => b.Key.status == b.Value))) { Place = i; return now = Wheel[i].Name; }
            }
            if (follow) return now = "HUD MODE";
            if (laser && all) return now = "LASED ONLY";
            return now = Custom;
        }
    }
}
