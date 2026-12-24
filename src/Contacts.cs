using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CouchPilot
{
    // What the player's side has just spotted, and the button that takes the next one as target.
    internal static class Contacts
    {
        internal sealed class Contact { internal Unit Unit; internal float Seen; internal bool Taken; }

        internal static readonly List<Contact> Fresh = new List<Contact>();
        private static readonly Dictionary<PersistentID, float> lastSeen = new Dictionary<PersistentID, float>();
        private static readonly Press press = new Press();
        private static FactionHQ side;
        private static float sideSince, nextLook;
        private static Unit picked;

        internal static string Note;       // short answer to the button
        internal static float NoteUntil;
        internal static float NewUntil;    // the line shows until then

        internal static Aircraft Plane
        {
            get
            {
                Aircraft a;
                if (!GameManager.GetLocalAircraft(out a) || a == null || a.disabled) return null;
                return a;
            }
        }

        internal static void Tick()
        {
            FactionHQ hq;
            if (!GameManager.GetLocalHQ(out hq)) hq = null;
            if (hq != side)
            {
                if (side != null) side.onDiscoverUnit -= Discovered;
                side = hq;
                Fresh.Clear(); lastSeen.Clear(); picked = null; Note = null; NewUntil = 0f;
                sideSince = Time.timeSinceLevelLoad;
                if (side != null) side.onDiscoverUnit += Discovered;
            }
            if (side == null) { press.Tick(false, Time.unscaledTime, 1f); return; }
            if (Time.timeSinceLevelLoad >= nextLook || nextLook > Time.timeSinceLevelLoad + 5f) { nextLook = Time.timeSinceLevelLoad + 1f; Again(); }
            float oldest = Time.timeSinceLevelLoad - Plugin.ContactSeconds.Value;
            Fresh.RemoveAll(c => c.Seen < oldest || !Worth(c.Unit));

            // A tap in flight. Held, the button still opens the game's own wheel.
            press.Tick(Pad.Left.Held, Time.unscaledTime, Mathf.Max(0.25f, PlayerSettings.pressDelay));
            if (MapPad.Mode != MapPad.State.Off || DynamicMap.mapMaximized || RadialMenuMain.IsInUse() || Screens.Busy) press.Drop();
            if (press.Tapped && Plane != null) Next();
        }

        private static void Discovered(PersistentID id)
        {
            Unit u;
            if (!UnitRegistry.TryGetUnit(id, out u)) return;
            lastSeen[id] = Time.timeSinceLevelLoad;
            Add(u);
        }

        // One the side had lost for a while counts as new when it turns up again.
        private static void Again()
        {
            foreach (KeyValuePair<PersistentID, TrackingInfo> t in side.trackingDatabase)
            {
                float before, now = t.Value.lastSpottedTime;
                bool known = lastSeen.TryGetValue(t.Key, out before);
                lastSeen[t.Key] = now;
                Unit u;
                if (known && now - before > 90f && t.Value.TryGetUnit(out u)) Add(u);
            }
        }

        private static void Add(Unit u)
        {
            // What the side already knew on joining is not news.
            if (Time.timeSinceLevelLoad - sideSince < 3f || !Worth(u)) return;
            Contact c = Fresh.Find(x => x.Unit == u);
            if (c == null) Fresh.Add(c = new Contact { Unit = u });
            c.Seen = Time.timeSinceLevelLoad;
            c.Taken = false;
            NewUntil = Time.unscaledTime + 12f;
        }

        internal static bool Hostile(Unit u) { return u != null && !u.disabled && u.NetworkHQ != null && u.NetworkHQ != side; }

        private static bool Worth(Unit u)
        {
            if (!Hostile(u) || u.definition == null || u is Missile || u is PilotDismounted || u.definition is SceneryDefinition) return false;
            if (!(u.definition is BuildingDefinition)) return true;
            Aircraft a = Plane;
            return a != null && a.definition.ThreatPosedBy(u.definition.roleIdentity) > 0.05f;
        }

        internal static bool Position(Unit u, out Vector3 at)
        {
            at = Vector3.zero;
            GlobalPosition p;
            if (u == null || side == null || !side.TryGetKnownPosition(u, out p)) return false;
            at = p.ToLocalPosition();
            return true;
        }

        internal static float Metres(Unit u)
        {
            Vector3 at; Aircraft a = Plane;
            return a != null && Position(u, out at) ? Vector3.Distance(at, a.transform.position) : 1e6f;
        }

        internal static float Danger(Unit u)
        {
            Aircraft a = Plane;
            if (a == null || u == null) return 0f;
            WeaponStation w = a.weaponManager == null ? null : a.weaponManager.currentWeaponStation;
            float opportunity = w == null || w.WeaponInfo == null ? 0f : w.CalcOpportunityThreat(u.definition, a).opportunity, reach = 0f;
            if (u.weaponStations != null)
                foreach (WeaponStation s in u.weaponStations)
                    if (s != null && s.WeaponInfo != null && s.WeaponInfo.effectiveness.antiAir > 0f) reach = Mathf.Max(reach, s.WeaponInfo.targetRequirements.maxRange);
            return Logic.Danger(a.definition.ThreatPosedBy(u.definition.roleIdentity), opportunity, Metres(u), reach);
        }

        internal static List<Contact> Ranked() { return Fresh.OrderBy(c => c.Taken).ThenByDescending(c => Danger(c.Unit)).ToList(); }

        internal static Unit Top()
        {
            List<Contact> r = Ranked();
            return r.Count > 0 && !r[0].Taken ? r[0].Unit : null;
        }

        internal static string Name(Unit u)
        {
            string code = u.definition.code, name = u.definition.unitName;
            return string.IsNullOrEmpty(code) || name.IndexOf(code, StringComparison.OrdinalIgnoreCase) >= 0 ? name : code.Replace('_', ' ') + " " + name;
        }

        internal static string Place(Unit u)
        {
            Vector3 at; Aircraft a = Plane;
            if (a == null || !Position(u, out at)) return "";
            Vector3 way = at - a.transform.position, nose = a.transform.forward;
            way.y = nose.y = 0f;
            return UnitConverter.DistanceReading(Vector3.Distance(at, a.transform.position)) + ", " + Logic.Clock(Vector3.SignedAngle(nose, way, Vector3.up)) + " o'clock";
        }

        private static void Next()
        {
            List<Contact> r = Ranked();
            if (r.Count == 0) { Say("NO NEW CONTACTS"); return; }
            if (r[0].Taken) { foreach (Contact c in r) c.Taken = false; r = Ranked(); if (r.Count > 1 && r[0].Unit == picked) r.Reverse(0, 2); }
            r[0].Taken = true;
            Take(r[0].Unit);
        }

        internal static void Seen(Unit u) { Contact c = Fresh.Find(x => x.Unit == u); if (c != null) c.Taken = true; }

        private static void Take(Unit u)
        {
            CombatHUD hud = SceneSingleton<CombatHUD>.i;
            if (hud == null || hud.aircraft == null) return;
            bool cleared = false;
            if (SceneSingleton<TargetListSelector>.i.CheckExclusions(u)) { Filters.Apply(Filters.Everything); cleared = true; }
            // One trigger pull fires at every target there is, so by default this one stands alone.
            if (!Plugin.KeepTargets.Value) hud.DeselectAll(false);
            else
            {
                if (picked != null && picked != u && hud.IsTargetSelected(picked)) hud.DeSelectUnit(picked);
                if (hud.IsTargetSelected(u)) hud.DeSelectUnit(u);
            }
            hud.SelectUnit(u);
            picked = u;
            Say("TARGET: " + Name(u) + ", " + Place(u) + (cleared ? "  (filter off)" : ""));
        }

        private static void Say(string s) { Note = s; NoteUntil = Time.unscaledTime + 3f; }
    }
}
