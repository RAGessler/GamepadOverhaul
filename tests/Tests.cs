using System;
using CouchPilot;

internal static class Tests
{
    private static int bad, all;
    private static void Is(object got, object want, string what) { all++; if (!Equals(got, want)) { bad++; Console.WriteLine("FAIL " + what + ": got " + got + ", want " + want); } }
    private static int Main()
    {
        Is(Logic.Clock(0f), 12, "ahead"); Is(Logic.Clock(60f), 2, "2 o'clock"); Is(Logic.Clock(-90f), 9, "left"); Is(Logic.Clock(180f), 6, "behind");
        Is(Logic.Clock(-14f), 12, "just left of the nose"); Is(Logic.Clock(-16f), 11, "11 o'clock"); Is(Logic.Clock(359f), 12, "full turn");
        Is(Logic.Slice(0f, 1f, 8, 0.4f), 0, "up"); Is(Logic.Slice(1f, 0f, 8, 0.4f), 2, "right"); Is(Logic.Slice(0f, -1f, 8, 0.4f), 4, "down"); Is(Logic.Slice(-1f, 0f, 8, 0.4f), 6, "left slice");
        Is(Logic.Slice(-0.3f, 0.95f, 8, 0.4f), 0, "a little left of up"); Is(Logic.Slice(-0.7f, 0.7f, 8, 0.4f), 7, "up left"); Is(Logic.Slice(0.1f, 0.1f, 8, 0.4f), -1, "middle");
        float x = 0.1f, y = 0.1f; Logic.Curve(ref x, ref y, 0.2f); Is(x == 0f && y == 0f, true, "dead zone");
        x = 1f; y = 0f; Logic.Curve(ref x, ref y, 0.2f); Is(Math.Abs(x - 1f) < 0.001f, true, "full stick");
        x = 0.5f; y = 0f; Logic.Curve(ref x, ref y, 0.2f); Is(x > 0.1f && x < 0.3f, true, "half stick is slow");
        Is(Logic.Step(100f, 0f, 40f, 20f, 1, 0) > 0f, true, "to the right"); Is(Logic.Step(100f, 0f, 40f, 20f, -1, 0) < 0f, true, "not to the left");
        Is(Logic.Step(100f, 0f, 40f, 20f, 1, 0) < Logic.Step(80f, 40f, 40f, 20f, 1, 0), true, "the same row first");
        Is(Logic.Step(3f, 200f, 40f, 20f, 1, 0) < 0f, true, "not straight up when going right");
        Is(Logic.Step(-50f, -17f, 30f, 30f, 0, -1) < 0f, true, "not sideways when going down");
        Is(Logic.Step(20f, -30f, 40f, 20f, 0, -1) > 0f, true, "down to a button that is a little aside");
        Is(Logic.Step(378f, 0f, 30f, 28f, 1, 0) < Logic.Step(305f, -82f, 120f, 28f, 1, 0), true, "the far end of the row before the row below");
        Is(Logic.Slow(120f, 100f, 0.6f), 1f, "full speed outside the circle"); Is(Logic.Slow(0f, 100f, 0.6f) < 0.55f && Logic.Slow(0f, 100f, 0.6f) > 0.15f, true, "slow on top of a unit, never stuck");
        Is(Logic.Slow(20f, 100f, 0.6f) < Logic.Slow(80f, 100f, 0.6f), true, "slower the closer"); Is(Logic.Slow(0f, 100f, 0f), 1f, "off means off"); Is(Logic.Slow(0f, 100f, 5f) > 0.1f, true, "never quite stopped");
        Is(Logic.Step(300f, -120f, 60f, 20f, 0, -1) < 0f, true, "well aside is not below"); Is(Logic.Step(300f, -120f, 60f, 20f, 0, -1, true) > 0f, true, "unless asked loosely");
        Is(Logic.Step(0f, -300f, 60f, 20f, 0, -1, true) < Logic.Step(300f, -120f, 60f, 20f, 0, -1, true), true, "and straight below still wins");
        Is(Logic.Legible(1f, 0.9f), false, "white on near white"); Is(Logic.Legible(1f, 0.2f), true, "white on grey"); Is(Logic.Legible(0f, 0.9f), true, "black on white");
        // A mission list as on the screen: rows 485 wide and 17 high, 18 apart, tabs 91 wide on their left, filter labels above.
        for (int from = 0; from < 11; from++) foreach (int way in new[] { -1, 1 })
        {
            int best = -1; float least = float.MaxValue;
            for (int to = 0; to < 11; to++) { float c = to == from ? -1f : Logic.Step(0f, (from - to) * 18f, 485f, 17f, 0, -way, true); if (c >= 0f && c < least) { least = c; best = to; } }
            for (int tab = 0; tab < 7; tab++) { float c = Logic.Step(-290f, from * 18f - tab * 24f, 288f, 20f, 0, -way, true); if (c >= 0f && c < least) { least = c; best = 100 + tab; } }
            for (int label = 0; label < 4; label++) { float c = Logic.Step(20f + label * 50f, from * 18f + 21f, 270f, 16f, 0, -way, true); if (c >= 0f && c < least) { least = c; best = 200 + label; } }
            int want = from + way;
            if (want >= 0 && want < 11) Is(best, want, "mission list, one " + (way > 0 ? "down" : "up") + " from row " + from);
        }
        var r = new Repeat(); Is(r.Fires(true, true, 0f), true, "at once"); Is(r.Fires(false, true, 0.2f), false, "not yet"); Is(r.Fires(false, true, 0.41f), true, "repeats"); Is(r.Fires(false, false, 9f), false, "let go");
        var p = new Press(); p.Tick(true, 0f, 0.3f); Is(p.Tapped, false, "no tap while held"); p.Tick(false, 0.1f, 0.3f); Is(p.Tapped, true, "tap");
        p.Tick(true, 1f, 0.3f); p.Tick(true, 1.31f, 0.3f); Is(p.HoldBegan && p.Holding, true, "hold"); p.Tick(false, 2f, 0.3f); Is(p.HoldEnded && !p.Tapped, true, "hold ends, no tap");
        p.Tick(true, 3f, 0.3f); p.Drop(); p.Tick(false, 3.1f, 0.3f); Is(p.Tapped || p.HoldEnded, false, "dropped");
        p.Tick(true, 4f, 0.3f); p.Tick(false, 4.1f, 0.3f); Is(p.Tapped, true, "works again after a drop");
        Console.WriteLine(bad == 0 ? "ok " + all + " checks" : bad + " of " + all + " failed");
        return bad;
    }
}
