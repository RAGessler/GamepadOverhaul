using System;
using UnityEngine;

namespace GamepadOverhaul
{
    // What there is to say about a unit, from what the player's side knows.
    internal static class Units
    {
        internal static Aircraft Plane
        {
            get
            {
                Aircraft a;
                if (!GameManager.GetLocalAircraft(out a) || a == null || a.disabled) return null;
                return a;
            }
        }
        private static FactionHQ Side { get { FactionHQ hq; return GameManager.GetLocalHQ(out hq) ? hq : null; } }

        internal static bool Hostile(Unit u) { return u != null && !u.disabled && u.NetworkHQ != null && u.NetworkHQ != Side; }

        private static bool Position(Unit u, out Vector3 at)
        {
            at = Vector3.zero;
            GlobalPosition p;
            FactionHQ side = Side;
            if (u == null || side == null || !side.TryGetKnownPosition(u, out p)) return false;
            at = p.ToLocalPosition();
            return true;
        }

        internal static float Metres(Unit u)
        {
            Vector3 at; Aircraft a = Plane;
            return a != null && Position(u, out at) ? Vector3.Distance(at, a.transform.position) : 1e6f;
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
    }
}
