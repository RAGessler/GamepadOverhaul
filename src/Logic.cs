using System;

namespace CouchPilot
{
    // The sums behind the controls. Nothing from the game in here, so the tests can run without it.
    internal static class Logic
    {
        // Bearing off the nose in degrees, right positive, as a clock hour.
        public static int Clock(float bearing)
        {
            double turn = ((bearing % 360.0) + 360.0) % 360.0;
            int hour = (int)Math.Floor(turn / 30.0 + 0.5) % 12;
            return hour == 0 ? 12 : hour;
        }

        // Which slice of a wheel a stick points at, the first one straight up and on clockwise. -1 near the middle.
        public static int Slice(float x, float y, int count, float dead)
        {
            if (count < 1 || x * x + y * y < dead * dead) return -1;
            double angle = Math.Atan2(x, y) * 180.0 / Math.PI;
            double each = 360.0 / count;
            return (int)Math.Floor((((angle + each / 2) % 360.0) + 360.0) % 360.0 / each) % count;
        }

        // How urgent a contact is. Whatever can hurt us comes before whatever cannot, and first what can reach us from
        // where it is. Among the harmless, near before far.
        public static float Danger(float threat, float opportunity, float metres, float reach)
        {
            float near = 2000f / Math.Max(metres, 2000f);
            if (threat < 0.05f) return near * (1f + Math.Min(Math.Max(opportunity, 0f), 1f));
            return 10f + 10f * threat * Math.Min(2f, Math.Max(0.1f, reach / Math.Max(metres, 1f))) + near;
        }

        // Stick to speed: fine near the middle, full at the edge.
        public static void Curve(ref float x, ref float y, float dead)
        {
            float size = (float)Math.Sqrt(x * x + y * y);
            if (size <= dead) { x = y = 0f; return; }
            float t = Math.Min(1f, (size - dead) / (1f - dead)), want = 0.25f * t + 0.75f * t * t;
            x *= want / size;
            y *= want / size;
        }

        // How much of its speed a stick keeps near something to pick: all of it at the edge of the circle, the least on top of it.
        public static float Slow(float distance, float circle, float strength)
        {
            if (circle <= 0f || distance >= circle) return 1f;
            float t = Math.Max(0f, distance) / circle;
            return 1f - Math.Min(1f, Math.Max(0f, strength)) * 0.8f * (1f - t * t);
        }

        // Cost of moving the highlight to a box dx, dy away in a direction. Negative if it is not that way.
        // wide and high are half the two boxes' sizes added up, so boxes that overlap are in the same row or column.
        public static float Step(float dx, float dy, float wide, float high, int wayX, int wayY)
        {
            float along = dx * wayX + dy * wayY, across = wayX != 0 ? Math.Abs(dy) : Math.Abs(dx);
            float gap = Math.Max(0f, along - (wayX != 0 ? wide : high)), aside = Math.Max(0f, across - (wayX != 0 ? high : wide));
            if (along < 2f || aside > gap * 1.5f + 1f) return -1f;
            return gap + aside * 6f + across * 0.3f;
        }
    }

    // A held button that acts once, then again and again.
    internal sealed class Repeat
    {
        private float next;
        public bool Fires(bool down, bool held, float now)
        {
            if (down) { next = now + 0.4f; return true; }
            if (!held || now < next) return false;
            next = now + 0.12f;
            return true;
        }
    }

    // Tells a tap from a hold. A hold counts as soon as it is long enough, a tap when it is let go.
    internal sealed class Press
    {
        private float since;
        private bool on, spent;
        public bool Tapped, HoldBegan, HoldEnded, Holding;
        public void Tick(bool held, float now, float holdTime)
        {
            Tapped = HoldBegan = HoldEnded = false;
            if (held && !on) { on = true; spent = false; since = now; }
            if (on && held && !spent && now - since >= holdTime) { spent = true; Holding = HoldBegan = true; }
            if (on && !held)
            {
                on = false;
                if (Holding) { Holding = false; HoldEnded = true; }
                else if (!spent) Tapped = true;
            }
        }
        // Forget the press under way, so that letting go does nothing.
        public void Drop() { spent = true; Holding = false; }
    }
}
