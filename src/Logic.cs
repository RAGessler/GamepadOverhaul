using System;

namespace GamepadOverhaul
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

        // Stick to speed: fine near the middle, full at the edge.
        public static void Curve(ref float x, ref float y, float dead)
        {
            float size = (float)Math.Sqrt(x * x + y * y);
            if (size <= dead) { x = y = 0f; return; }
            float t = Math.Min(1f, (size - dead) / (1f - dead)), want = 0.25f * t + 0.75f * t * t;
            x *= want / size;
            y *= want / size;
        }

        // Can letters of one brightness be read on a ground of another? Both 0 to 1, as the eye sees them.
        public static bool Legible(float letters, float ground)
        {
            float hi = Math.Max(letters, ground), lo = Math.Min(letters, ground);
            return (hi + 0.05f) / (lo + 0.05f) >= 2.5f;
        }

        // How much of its speed a stick keeps near something to pick: all of it at the edge of the circle, the least on top of it.
        public static float Slow(float distance, float circle, float strength)
        {
            if (circle <= 0f || distance >= circle) return 1f;
            float t = Math.Max(0f, distance) / circle;
            return 1f - Math.Min(1f, Math.Max(0f, strength)) * 0.8f * (1f - t * t);
        }

        // A round step near this size: 1, 2 or 5 and as many noughts as it takes.
        public static float Round(float size)
        {
            if (!(size > 0f)) return 1f;
            double ten = Math.Pow(10.0, Math.Floor(Math.Log10(size) + 0.0001)), n = size / ten;
            return (float)(ten * (n < 1.5 ? 1 : n < 3.5 ? 2 : n < 7.5 ? 5 : 10));
        }

        // The next mark that way on a scale with marks every so often.
        public static float Notch(float value, float every, int way)
        {
            double at = (double)value / every;
            return (float)((way > 0 ? Math.Floor(at + 0.01) + way : Math.Ceiling(at - 0.01) + way) * every);
        }

        // Does a button with these words on it, and this name in the game, lead back out? 1 by its words, 2 by its name, 3 if there is nothing better.
        public static int LeadsOut(string words, string name, bool mainMenu)
        {
            string w = (words ?? "").Trim(' ', '<', '>', '\n').ToLowerInvariant(), n = (name ?? "").ToLowerInvariant();
            string first = w.Split(' ', '\n')[0];
            if (first == "back" || first == "cancel" || first == "close" || first == "return" || w == "no" || w == "x") return 1;
            // Words that say something else count for more than a name. A picture has none.
            bool picture = w.Length <= 1 || w.StartsWith("\\u"); // the game writes some as the number of a symbol
            if ((picture || n.Contains("exit_") || n.Contains("cancel")) && (n.Contains("back") || n.Contains("cancel") || n.Contains("close") || n.Contains("exit_") || n.Contains("dismiss"))) return w == "ok" ? 3 : 2;
            if (w == "ok" || w == "okay" || w == "done" || w == "dismiss") return 3;
            return mainMenu && w == "main menu" ? 3 : 0; // in a mission that would give up the mission
        }

        // A button's name as it is said on this mod's hints.
        public static string Short(string name)
        {
            string n = name.Trim().ToUpperInvariant();
            if (n == "LEFT SHOULDER") return "LB";
            if (n == "RIGHT SHOULDER") return "RB";
            if (n == "LEFT TRIGGER") return "LT";
            if (n == "RIGHT TRIGGER") return "RT";
            if (n == "LEFT STICK BUTTON") return "L-STICK CLICK";
            if (n == "RIGHT STICK BUTTON") return "R-STICK CLICK";
            return n.StartsWith("D-PAD ") ? n.Substring(6) : n;
        }

        // Cost of moving the highlight to a box dx, dy away in a direction. Negative if it is not that way.
        // wide and high are half the two boxes' sizes added up, so boxes that overlap are in the same row or column. Loose takes what is well aside too.
        public static float Step(float dx, float dy, float wide, float high, int wayX, int wayY, bool loose = false)
        {
            float along = dx * wayX + dy * wayY, across = wayX != 0 ? Math.Abs(dy) : Math.Abs(dx);
            float gap = Math.Max(0f, along - (wayX != 0 ? wide : high)), aside = Math.Max(0f, across - (wayX != 0 ? high : wide));
            if (along < 2f || aside > (loose ? along * 4f : gap * 1.5f + 1f)) return -1f;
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
