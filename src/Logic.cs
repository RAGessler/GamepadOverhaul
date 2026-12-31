using System;

namespace GamepadOverhaul
{
    public enum PadLook { Auto, Xbox, PlayStation3, PlayStation4, PlayStation5, Nintendo }

    // The sums behind the controls. Nothing from the game in here, so the tests can run without it.
    internal static class Logic
    {
        // Which slice of a wheel a stick points at, the first one straight up and on clockwise. -1 near the middle.
        public static int Slice(float x, float y, int count, float dead)
        {
            if (count < 1 || x * x + y * y < dead * dead) return -1;
            double angle = Math.Atan2(x, y) * 180.0 / Math.PI;
            double each = 360.0 / count;
            return (int)Math.Floor((((angle + each / 2) % 360.0) + 360.0) % 360.0 / each) % count;
        }

        // ---- the filters on the wheel, written as "NAME: BUTTON, BUTTON" ----

        private static string Plain(string s) { return string.Join(" ", (s ?? "").Split(new[] { ' ', '\n', '\r', '\t', '_' }, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant(); }
        // The name and then the buttons, as they are written in the game. Null when it cannot be read.
        public static string[] Read(string line)
        {
            int at = (line ?? "").IndexOf(':');
            if (at < 1) return null;
            string name = Plain(line.Substring(0, at).Replace(",", ", "));
            var all = new System.Collections.Generic.List<string> { name };
            foreach (string part in line.Substring(at + 1).Split(',')) if (Plain(part) != "") all.Add(Plain(part));
            return name == "" || all.Count < 2 ? null : all.ToArray();
        }
        public static string Button(string label) { return Plain(label); }

        // A name for a filter put together by the player: what it lets through, on two lines at most.
        public static string Called(bool enemy, bool friendly, string[] types, string[] kinds)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (string t in types) if (t != "GND" || kinds == null) parts.Add(t);
            if (kinds != null && Array.IndexOf(types, "GND") >= 0) parts.AddRange(kinds);
            string side = enemy == friendly ? (enemy ? "ANY " : "NO SIDE ") : enemy ? "" : "FRIENDLY ";
            if (parts.Count == 0) return "NOTHING";
            if (kinds == null && types.Length == Types.Length) return enemy == friendly ? "ANY" : enemy ? "ENEMY" : "FRIENDLY";
            return side + parts[0] + (parts.Count == 1 ? "" : parts.Count == 2 ? ", " + parts[1] : ", +" + (parts.Count - 1));
        }
        // The game's filter buttons, as they are written on them.
        public static readonly string[] Sides = { "ENEMY", "FRIENDLY" }, Types = { "AIR", "BLD", "GND", "MSL", "SHP" }, Kinds = { "LCV", "TRUCK", "UGV", "AFV", "MBT", "ART", "AAA", "IR SAM", "R SAM", "RDR" };
        // LASER lets through only what is lased, on top of the others. HUD sets all the others itself, by the HUD mode there is.
        public const string Laser = "LASER", Hud = "HUD";
        private static readonly string[] Modes = { Laser, Hud };
        private static bool In(string[] on, string b) { return Array.IndexOf(on, b) >= 0; }
        private static string[] Those(string[] of, string[] on) { return Array.FindAll(of, b => Array.IndexOf(on, b) >= 0); }
        // Whether a button is lit for a filter. No kind of vehicle named means all of them, as long as there are vehicles.
        public static bool Lit(string[] on, string button)
        {
            if (In(on, Hud) && !In(Modes, button)) return false;
            if (Array.IndexOf(Kinds, button) < 0) return Array.IndexOf(on, button) >= 0;
            if (Array.IndexOf(on, "GND") < 0) return false;
            return Array.IndexOf(on, button) >= 0 || Array.TrueForAll(on, b => In(Sides, b) || In(Types, b) || In(Modes, b));
        }
        // The filter after one of its buttons is pressed. Vehicles and their kinds go together, and one side is always on.
        public static string[] Toggle(string[] on, string button)
        {
            var lit = new System.Collections.Generic.List<string>();
            foreach (string[] set in new[] { Sides, Types, Kinds, Modes }) foreach (string b in set) if (Lit(on, b)) lit.Add(b);
            bool now = !lit.Remove(button);
            if (now) lit.Add(button);
            if (button == Hud)
            {
                lit.RemoveAll(b => b != Laser && b != Hud);
                if (!now) { lit.Add(Sides[0]); lit.AddRange(Types); lit.AddRange(Kinds); }
            }
            else if (button != Laser && lit.Remove(Hud))
            {
                // From following the HUD back to a filter of its own, which starts with what was pressed.
                if (In(Sides, button)) { lit.AddRange(Types); lit.AddRange(Kinds); }
                else lit.Add(Sides[0]);
            }
            if (button == "GND") { lit.RemoveAll(b => Array.IndexOf(Kinds, b) >= 0); if (now) lit.AddRange(Kinds); }
            else if (Array.IndexOf(Kinds, button) >= 0)
            {
                lit.Remove("GND");
                if (lit.Exists(b => Array.IndexOf(Kinds, b) >= 0)) lit.Add("GND");
            }
            else if (Array.IndexOf(Sides, button) >= 0 && !lit.Exists(b => Array.IndexOf(Sides, b) >= 0)) lit.Add(button == Sides[0] ? Sides[1] : Sides[0]);
            string[] all = lit.ToArray(), kinds = Those(Kinds, all);
            var to = new System.Collections.Generic.List<string>(Those(Sides, all));
            to.AddRange(Those(Types, all));
            if (kinds.Length < Kinds.Length) to.AddRange(kinds);
            to.AddRange(Those(Modes, all));
            return to.ToArray();
        }
        // As it is written in the file. One that is the same as a usual one has its name.
        public static string Write(string[] on, string[] usual)
        {
            foreach (string line in usual)
            {
                string[] u = Read(line);
                if (u.Length == on.Length + 1 && Array.TrueForAll(on, b => Array.IndexOf(u, b, 1) >= 0)) return line;
            }
            string[] kinds = Those(Kinds, on);
            return (In(on, Laser) ? "LASED " : "") + (In(on, Hud) ? "HUD MODE" : Called(In(on, Sides[0]), In(on, Sides[1]), Those(Types, on), kinds.Length == 0 ? null : kinds)) + ": " + string.Join(", ", on);
        }
        // A picture of the game's by a shorter name, as it is written in the file: hudIcon_sam_friendly is sam.
        public static string Short0(string sprite) { return sprite.Replace("hudIcon_", "").Replace("_friendly", "").Replace("Icon", "").Replace('_', ' ').ToLowerInvariant(); }
        // One word to a line, or one thing to a line where there are several.
        public static string Lines(string name) { return name.Contains(", ") ? name.Replace(", ", "\n").Replace("LASED ", "LASED\n").Replace("FRIENDLY ", "FRIENDLY\n") : name.Replace(' ', '\n'); }

        // Where the wheel is, from the middle: -1 to 1 for edge to edge. 0.8 is where the game's own wheel opens on any
        // width of screen, the rest goes on from there to the edge.
        public static float Across(float share, float edge)
        {
            float far = Math.Abs(share), x = far <= 0.8f ? far * 815f : 652f + (edge - 652f) * (far - 0.8f) / 0.2f;
            return Math.Sign(share) * Math.Max(0f, Math.Min(x, edge));
        }
        // The other way round: how far that is.
        public static float Share(float x, float edge)
        {
            float far = Math.Abs(x);
            return Math.Sign(x) * (far <= 652f || edge <= 652f ? far / 815f : 0.8f + 0.2f * (far - 652f) / (edge - 652f));
        }
        public static string Side(float share, string less, string more) { int p = (int)Math.Round(share * 100f); return p == 0 ? "Center" : Math.Abs(p) + "% " + (p < 0 ? less : more); }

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

        // Steam's number for a kind of controller.
        public static PadLook Look(int type)
        {
            return type == 8 || type == 10 ? PadLook.Nintendo : type == 5 ? PadLook.PlayStation4 : type == 13 ? PadLook.PlayStation5 : type == 12 ? PadLook.PlayStation3 : PadLook.Xbox;
        }

        // A setting as it is written on its slider.
        public static string Percent(float v) { int p = (int)Math.Round(v * 100f); return p == 0 ? "Off" : p + "%"; }
        public static string Called(PadLook look, PadLook now)
        {
            if (look == PadLook.Auto) return "Auto (" + (now == PadLook.Auto ? "Xbox" : Called(now, now)) + ")";
            return look >= PadLook.PlayStation3 && look <= PadLook.PlayStation5 ? "PlayStation " + (3 + look - PadLook.PlayStation3) : look.ToString();
        }

        // Each button of the Xbox driver: its name, the name of its picture, then both for PlayStation and Nintendo.
        private static readonly string[][] buttons =
        {
            new[] { "A", "a", "Cross", "cross", "A", "a" }, new[] { "B", "b", "Circle", "circle", "B", "b" },
            new[] { "X", "x", "Square", "square", "X", "x" }, new[] { "Y", "y", "Triangle", "triangle", "Y", "y" },
            new[] { "Left Shoulder", "left_shoulder", "L1", "l1", "L", "l" }, new[] { "Right Shoulder", "right_shoulder", "R1", "r1", "R", "r" },
            new[] { "Left Trigger", "left_trigger", "L2", "l2", "ZL", "zl" }, new[] { "Right Trigger", "right_trigger", "R2", "r2", "ZR", "zr" },
            new[] { "Back", "back", "Select", "select", "Minus", "minus" }, new[] { "Start", "start", "Start", "start", "Plus", "plus" },
            new[] { "Guide", "xbox", "PS Button", "ps_button", "Home", "home" },
            new[] { "Left Stick Button", "left_stick/button", "L3", "left_stick/button", "Left Stick Button", "left_stick/button" },
            new[] { "Right Stick Button", "right_stick/button", "R3", "right_stick/button", "Right Stick Button", "right_stick/button" }
        };
        // What one of them is called on the controller in hand. kind: 0 for names, 1 for pictures. Null if it is called the same.
        private static string Called(string what, int kind, PadLook look, bool crossed)
        {
            int at = Array.FindIndex(buttons, b => b[kind] == what);
            if (at < 0 || look == PadLook.Xbox || look == PadLook.Auto) return null;
            if (look == PadLook.Nintendo) return buttons[crossed && at < 4 ? at ^ 1 : at][4 + kind];
            if (what == "Back" || what == "back") return look == PadLook.PlayStation5 ? (kind == 0 ? "Create" : "create") : look == PadLook.PlayStation4 ? (kind == 0 ? "Share" : "share") : buttons[at][2 + kind];
            if ((what == "Start" || what == "start") && look != PadLook.PlayStation3) return kind == 0 ? "Options" : "options";
            return buttons[at][2 + kind];
        }
        public static string Name(string name, PadLook look, bool crossed) { return name == null ? null : Called(name.Trim(), 0, look, crossed) ?? name; }

        // The game's pictures go by names such as controller/microsoft_xbox_360_controller/a.
        private const string XboxPictures = "controller/microsoft_xbox_360_controller/";
        public static string Picture(string key, PadLook look, bool crossed)
        {
            if (key == null || !key.StartsWith(XboxPictures, StringComparison.Ordinal)) return null;
            string set = look == PadLook.Nintendo ? "nintendo_switch_pro_controller" : look == PadLook.PlayStation5 ? "sony_dualsense" : look == PadLook.PlayStation4 ? "sony_dualshock_4" : look == PadLook.PlayStation3 ? "sony_dualshock_3" : null;
            if (set == null) return null;
            string what = key.Substring(XboxPictures.Length);
            return "controller/" + set + "/" + (Called(what, 1, look, crossed) ?? what);
        }

        // The Xbox driver's buttons with A and B, and X and Y, changed over.
        public static ushort Crossed(ushort b) { return (ushort)((b & 0x0FFF) | ((b & 0x5000) << 1) | ((b & 0xA000) >> 1)); }

        // The touchpad in a report of a PlayStation controller: 0 not pressed, 1 pressed on the left, 2 on the right, 3 in the
        // middle if that is a button of its own, -1 a report without it. Over Bluetooth a controller may send short ones, which
        // say that it is pressed but not where.
        public static int Touched(byte[] r, int length, bool five, bool three = false)
        {
            if (r == null || length < 10) return -1;
            bool cable = r[0] == 1 && length == 64, far = r[0] == (five ? 0x31 : 0x11);
            if (r[0] == 1 && !cable) return (r[7] & 2) != 0 ? 1 : 0;
            if (!cable && !far) return -1;
            int from = cable ? 1 : five ? 2 : 3, finger = from + (five ? 32 : 34);
            if (length < finger + 8) return -1;
            if ((r[from + (five ? 9 : 6)] & 2) == 0) return 0;
            if ((r[finger] & 0x80) != 0) finger += 4;                    // this finger is off it, so it is the other one
            if ((r[finger] & 0x80) != 0) return 1;
            int across = r[finger + 1] | (r[finger + 2] & 15) << 8;      // 1920 across
            return three && across >= 640 && across < 1280 ? 3 : across < 960 ? 1 : 2;
        }
        // The controller's own two small buttons in the same report: 1 Create or Share, 2 Options.
        public static int Small(byte[] r, int length, bool five)
        {
            if (r == null || length < 10) return 0;
            bool cable = r[0] == 1 && length == 64, far = r[0] == (five ? 0x31 : 0x11);
            int at = r[0] == 1 && !cable ? 6 : !cable && !far ? -1 : (cable ? 1 : five ? 2 : 3) + (five ? 8 : 5);
            return at < 0 || at >= length ? 0 : (r[at] >> 4) & 3;
        }

        // Steam's own layouts have the touchpad send Back from its left half and Start from its right. Where the player has
        // given that part of it something to do, those are taken out of what the Xbox driver says, so it does not do both.
        public sealed class Echo
        {
            public const ushort Start = 0x10, Back = 0x20;
            private int before, gone, part, at;
            // buttons: the driver's. pressed: as Touched. small: as Small. bound: 1 left, 2 right, 4 middle. ms: a clock.
            public ushort Heard(ushort buttons, int pressed, int small, int bound, int ms)
            {
                if (pressed != 0) { part = pressed; at = ms; }
                // Steam is a step behind the controller, so a short press may be over before its button arrives.
                else if (part != 0 && ms - at > 150) part = 0;
                int mine = part != 0 && (bound & (1 << (part - 1))) != 0 ? (part == 1 ? Back : part == 2 ? Start : Back | Start) : 0;
                int real = ((small & 1) != 0 ? Back : 0) | ((small & 2) != 0 ? Start : 0);
                gone = (gone | (mine & buttons & ~before & ~real)) & buttons; // until it is let go
                before = buttons;
                return (ushort)(buttons & ~gone);
            }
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

    // The ring of the game's wheels, between its two white lines, at 60 and 128.5, with a little air.
    internal static class Ring
    {
        internal const float Inner = 61.5f, Outer = 127f;
        // The least a box has to be moved sideways and made smaller to lie in it, at the height it has. One right above or
        // below the middle keeps clear of the outer line only. dear: what making it smaller costs against moving it by one.
        internal static void Fit(float x, float y, float halfWide, float halfHigh, float least, float dear, out float to, out float size)
        {
            float best = float.MaxValue; to = x; size = 1f;
            // What cannot fit at all goes halfway between the lines.
            if (System.Math.Abs(y) < Inner && x != 0f) to = (x < 0f ? -1f : 1f) * (Half(Inner, y) + Half(Outer, y)) / 2f;
            for (int i = 0; i <= 50; i++)
            {
                float k = 1f - i * 0.01f;
                if (k < least - 0.0001f) break;
                float w = halfWide * k, h = halfHigh * k, near = System.Math.Max(0f, System.Math.Abs(y) - h), far = System.Math.Abs(y) + h;
                if (far >= Outer) continue;
                float high = Half(Outer, far) - w, low = near >= Inner ? -high : Half(Inner, near) + w;
                if (low > high) continue;
                float side = near < Inner && x < 0f ? -1f : 1f, at = side * System.Math.Min(high, System.Math.Max(low, side * x));
                float cost = System.Math.Abs(at - x) + (1f - k) * dear;
                if (cost < best - 0.0001f) { best = cost; to = at; size = k; }
            }
        }
        private static float Half(float r, float y) { return (float)System.Math.Sqrt(r * r - y * y); }
    }

    // One button with a tap, a double tap and a hold. Where a double tap is wanted, a single one is only sure after the gap.
    internal sealed class Taps
    {
        private float since, until;
        private bool on, waiting;
        public bool Tapped, DoubleBegan, DoubleEnded, HoldBegan, HoldEnded, Doubling, Holding, Spent;
        public void Tick(bool held, float now, float holdTime, float gap, bool twice)
        {
            Tapped = DoubleBegan = DoubleEnded = HoldBegan = HoldEnded = false;
            if (waiting && now > until) { waiting = false; Tapped = true; }
            if (held && !on)
            {
                on = true; Spent = false; since = now;
                if (waiting) { waiting = false; Doubling = DoubleBegan = true; }
            }
            if (on && held && !Spent && !Doubling && !Holding && now - since >= holdTime) Holding = HoldBegan = true;
            if (on && !held)
            {
                on = false;
                if (Doubling) { Doubling = false; DoubleEnded = true; }
                else if (Holding) { Holding = false; HoldEnded = true; }
                else if (!Spent) { if (twice) { waiting = true; until = now + gap; } else Tapped = true; }
            }
        }
        // Forget what is under way. A button still down counts again once it has been let go.
        public void Drop(bool held) { Tapped = DoubleBegan = DoubleEnded = HoldBegan = HoldEnded = Doubling = Holding = waiting = false; on = Spent = held; }
    }
}
