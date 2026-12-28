using System;
using GamepadOverhaul;

internal static class Tests
{
    private static int bad, all;
    private static void Is(object got, object want, string what) { all++; if (!Equals(got, want)) { bad++; Console.WriteLine("FAIL " + what + ": got " + got + ", want " + want); } }
    private static int Main()
    {
        Is(Logic.LeadsOut("< BACK", "MenuExit_Button", true), 1, "back"); Is(Logic.LeadsOut("CLOSE WORKSHOP", "MenuExit_Button", true), 1, "close workshop"); Is(Logic.LeadsOut("\ue5cd", "button-danger-close", true), 2, "a cross"); Is(Logic.LeadsOut("\\ue5cd", "button-danger-close", true), 2, "a cross by its number"); Is(Logic.LeadsOut("\\ue5cd", "clear button", true), 0, "a cross that clears the search"); Is(Logic.LeadsOut("", "CloseButton", true), 2, "close by name");
        Is(Logic.LeadsOut("Main Menu", "Menu menu", true), 3, "main menu from the main menu"); Is(Logic.LeadsOut("Main Menu", "Menu menu", false), 0, "never gives up a mission"); Is(Logic.LeadsOut("Ok", "cancel button-subtle", true), 3, "ok"); Is(Logic.LeadsOut("Done", "DoneButton", false), 3, "done");
        Is(Logic.LeadsOut("LEAVE GAME", "LeaveButton", false), 0, "leaving the game is no way back"); Is(Logic.LeadsOut("Yes", "ExitButton", true), 0, "nor is yes"); Is(Logic.LeadsOut("EXIT GAME", "ExitButton", true), 0, "nor quitting"); Is(Logic.LeadsOut("Background", "Background", true), 0, "a background"); Is(Logic.LeadsOut("Create New Lobby", "Create Lobby", true), 0, "something else"); Is(Logic.LeadsOut("Close Air Support", "MissionSelectItem", true), 1, "a mission by that name, which its list rules out");
        Is(Logic.Short("D-Pad Left"), "LEFT", "D-pad left by name"); Is(Logic.Short("Right Stick Button"), "R-STICK CLICK", "stick click by name"); Is(Logic.Short("Left Shoulder"), "LB", "LB by name"); Is(Logic.Short("X"), "X", "X by name"); Is(Logic.Short("Right Trigger"), "RT", "RT by name");
        Is(Logic.Slice(0f, 1f, 8, 0.4f), 0, "up"); Is(Logic.Slice(1f, 0f, 8, 0.4f), 2, "right"); Is(Logic.Slice(0f, -1f, 8, 0.4f), 4, "down"); Is(Logic.Slice(-1f, 0f, 8, 0.4f), 6, "left slice");
        Is(Logic.Slice(-0.3f, 0.95f, 8, 0.4f), 0, "a little left of up"); Is(Logic.Slice(-0.7f, 0.7f, 8, 0.4f), 7, "up left"); Is(Logic.Slice(0.1f, 0.1f, 8, 0.4f), -1, "middle");
        Is(Logic.Slice(0f, 1f, 6, 0.4f), 0, "six: up"); Is(Logic.Slice(0.8f, 0.5f, 6, 0.4f), 1, "six: upper right"); Is(Logic.Slice(0.8f, -0.5f, 6, 0.4f), 2, "six: lower right"); Is(Logic.Slice(0.3f, -0.9f, 6, 0.4f), 3, "six: down, a little off"); Is(Logic.Slice(-0.8f, -0.5f, 6, 0.4f), 4, "six: lower left"); Is(Logic.Slice(-0.8f, 0.5f, 6, 0.4f), 5, "six: upper left");
        Is(string.Join("|", Logic.Read("air defence: Enemy, GND,IR_SAM ,, R  SAM")), "AIR DEFENCE|ENEMY|GND|IR SAM|R SAM", "a filter as written"); Is(Logic.Read("SHIPS"), null, "no buttons"); Is(Logic.Read("SHIPS: ,"), null, "nothing after the colon"); Is(Logic.Read(null), null, "nothing at all"); Is(Logic.Read(": SHP"), null, "no name"); Is(Logic.Read("AAA, +2: ENEMY")[0], "AAA, +2", "a name with a comma"); Is(Logic.Button("IR\nSAM"), "IR SAM", "a button on two lines");
        Is(Logic.Called(true, false, new[] { "GND" }, new[] { "AAA", "R SAM" }), "AAA, R SAM", "two kinds"); Is(Logic.Called(true, false, new[] { "GND" }, new[] { "AAA", "R SAM", "RDR" }), "AAA, +2", "three kinds"); Is(Logic.Called(false, true, new[] { "SHP" }, null), "FRIENDLY SHP", "own ships"); Is(Logic.Called(true, true, new[] { "AIR", "GND" }, null), "ANY AIR, GND", "both sides"); Is(Logic.Called(true, false, new[] { "AIR" }, new[] { "AAA" }), "AIR", "kinds without vehicles do not count"); Is(Logic.Called(true, false, new string[0], null), "NOTHING", "nothing on");
        { Func<string, string, string> press = (from, b) => string.Join(",", Logic.Toggle(from.Split(','), b)); string[] usual = { "VEHICLES: ENEMY, GND", "SAMS: ENEMY, GND, IR SAM, R SAM" };
        Is(press("ENEMY,AIR", "SHP"), "ENEMY,AIR,SHP", "one type more"); Is(press("ENEMY,AIR", "AIR"), "ENEMY", "and none"); Is(press("ENEMY,AIR", "GND"), "ENEMY,AIR,GND", "vehicles bring all kinds"); Is(press("ENEMY,GND", "LCV"), "ENEMY,GND,TRUCK,UGV,AFV,MBT,ART,AAA,IR SAM,R SAM,RDR", "all kinds but one"); Is(press(press("ENEMY,GND", "LCV"), "LCV"), "ENEMY,GND", "and all again");
        Is(press("ENEMY", "AAA"), "ENEMY,GND,AAA", "a kind brings vehicles"); Is(press("ENEMY,GND,AAA", "AAA"), "ENEMY", "the last kind takes them along"); Is(press("ENEMY,GND,AAA", "GND"), "ENEMY", "vehicles off, kinds too"); Is(press("ENEMY,AIR", "ENEMY"), "FRIENDLY,AIR", "never no side"); Is(press("ENEMY,AIR", "FRIENDLY"), "ENEMY,FRIENDLY,AIR", "both sides on");
        Is(Logic.Lit(new[] { "ENEMY", "AIR" }, "AAA"), false, "no vehicles, no kinds"); Is(Logic.Lit(new[] { "ENEMY", "GND" }, "AAA"), true, "vehicles, all kinds"); Is(Logic.Lit(new[] { "ENEMY", "GND", "NONE" }, "AAA"), false, "unless something else is named");
        Is(Logic.Write(new[] { "GND", "ENEMY" }, usual), "VEHICLES: ENEMY, GND", "a usual one keeps its name"); Is(Logic.Write(new[] { "ENEMY", "GND", "AAA" }, usual), "AAA: ENEMY, GND, AAA", "a new one gets one"); Is(Logic.Write(new[] { "ENEMY", "AIR", "BLD", "GND", "MSL", "SHP" }, usual), "ENEMY: ENEMY, AIR, BLD, GND, MSL, SHP", "every enemy"); }
        Is(Logic.Lines("AIR DEFENCE"), "AIR\nDEFENCE", "one word to a line"); Is(Logic.Lines("AAA, R SAM"), "AAA\nR SAM", "one kind to a line");
        Is(Math.Abs(Logic.Across(0.8f, 804f) - 652f) < 0.01f, true, "where the game's wheel is"); Is(Math.Abs(Logic.Across(0.8f, 1124f) - 652f) < 0.01f, true, "on a wide screen too"); Is(Math.Abs(Logic.Across(-1f, 1124f) + 1124f) < 0.01f, true, "the left edge"); Is(Logic.Across(0f, 804f), 0f, "the middle"); Is(Logic.Across(0.8f, 564f), 564f, "never off a narrow screen");
        Is(Logic.Side(0f, "Left", "Right"), "Center", "in the middle"); Is(Logic.Side(-0.35f, "Left", "Right"), "35% Left", "to the left"); Is(Logic.Side(0.8f, "Left", "Right"), "80% Right", "to the right");
        Is(Logic.Crossed(0x1000), (ushort)0x2000, "A to B"); Is(Logic.Crossed(0x2000), (ushort)0x1000, "B to A"); Is(Logic.Crossed(0x4000), (ushort)0x8000, "X to Y"); Is(Logic.Crossed(0x8000), (ushort)0x4000, "Y to X"); Is(Logic.Crossed(0x0FFF), (ushort)0x0FFF, "the others stay"); for (int b = 0; b < 65536; b += 257) if (Logic.Crossed(Logic.Crossed((ushort)b)) != b) Is(b, -1, "twice is as before");
        Is(Logic.Look(10), PadLook.Nintendo, "Switch Pro"); Is(Logic.Look(8), PadLook.Nintendo, "a pair of Joy-Cons"); Is(Logic.Look(5), PadLook.PlayStation4, "DualShock 4"); Is(Logic.Look(13), PadLook.PlayStation5, "DualSense"); Is(Logic.Look(3), PadLook.Xbox, "Xbox One"); Is(Logic.Look(14), PadLook.Xbox, "Steam Deck"); Is(Logic.Look(-1), PadLook.Xbox, "unknown");
        Is(Logic.Percent(0f), "Off", "nothing is off"); Is(Logic.Percent(0.35f), "35%", "a share"); Is(Logic.Percent(2.5f), "250%", "more than all"); Is(Logic.Called(PadLook.Auto, PadLook.Nintendo), "Auto (Nintendo)", "what Steam says"); Is(Logic.Called(PadLook.PlayStation4, PadLook.Xbox), "PlayStation 4", "chosen by hand"); Is(Logic.Called(PadLook.Auto, PadLook.PlayStation5), "Auto (PlayStation 5)", "told by Steam");
        Is(Logic.Name("X", PadLook.Nintendo, true), "Y", "the left button of a Nintendo pad"); Is(Logic.Name("A", PadLook.Nintendo, true), "B", "its lower one"); Is(Logic.Name("X", PadLook.Nintendo, false), "X", "by its letter"); Is(Logic.Name("Left Shoulder", PadLook.Nintendo, true), "L", "its shoulder"); Is(Logic.Name("X", PadLook.PlayStation5, false), "Square", "square"); Is(Logic.Name("Back", PadLook.PlayStation5, false), "Create", "create"); Is(Logic.Name("Back", PadLook.PlayStation4, false), "Share", "share"); Is(Logic.Name("Start", PadLook.PlayStation4, false), "Options", "options"); Is(Logic.Name("X", PadLook.Xbox, false), "X", "Xbox stays"); Is(Logic.Name("D-Pad Up", PadLook.Nintendo, true), "D-Pad Up", "the cross stays");
        const string box = "controller/microsoft_xbox_360_controller/"; Is(Logic.Picture(box + "x", PadLook.Nintendo, true), "controller/nintendo_switch_pro_controller/y", "its picture"); Is(Logic.Picture(box + "left_stick/button", PadLook.Nintendo, true), "controller/nintendo_switch_pro_controller/left_stick/button", "stick picture"); Is(Logic.Picture(box + "dpad/up", PadLook.PlayStation4, false), "controller/sony_dualshock_4/dpad/up", "cross picture"); Is(Logic.Picture(box + "a", PadLook.PlayStation5, false), "controller/sony_dualsense/cross", "PlayStation picture"); Is(Logic.Picture(box + "a", PadLook.Xbox, false), null, "Xbox pictures stay"); Is(Logic.Picture("controller/keyboard/a", PadLook.Nintendo, true), null, "so do the keyboard's");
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
        Is(Logic.Round(0.01f), 0.01f, "one percent"); Is(Logic.Round(0.009f), 0.01f, "nearly"); Is(Logic.Round(0.025f), 0.02f, "a scale to 2.5"); Is(Logic.Round(1f), 1f, "a scale to 100"); Is(Logic.Round(0.6f), 0.5f, "a scale to 60"); Is(Logic.Round(50f), 50f, "a scale to 5000"); Is(Logic.Round(0f), 1f, "no scale");
        float fuel = 0f; for (int i = 0; i < 100; i++) { fuel = Logic.Notch(fuel, 0.01f, 1); if (Math.Abs(fuel * 100f - (i + 1)) > 0.001f) Is(fuel, i + 1, "one percent at a time, up"); } Is(Math.Abs(fuel - 1f) < 0.0001f, true, "a hundred steps up");
        for (int i = 0; i < 100; i++) fuel = Logic.Notch(fuel, 0.01f, -1); Is(Math.Abs(fuel) < 0.0001f, true, "a hundred steps down");
        Is(Math.Abs(Logic.Notch(0.374f, 0.01f, 1) - 0.38f) < 0.0001f, true, "up to the next mark"); Is(Math.Abs(Logic.Notch(0.374f, 0.01f, -1) - 0.37f) < 0.0001f, true, "down to the next mark"); Is(Math.Abs(Logic.Notch(0.37f, 0.1f, 1) - 0.4f) < 0.0001f, true, "coarse, up");
        var r = new Repeat(); Is(r.Fires(true, true, 0f), true, "at once"); Is(r.Fires(false, true, 0.2f), false, "not yet"); Is(r.Fires(false, true, 0.41f), true, "repeats"); Is(r.Fires(false, false, 9f), false, "let go");
        var p = new Press(); p.Tick(true, 0f, 0.3f); Is(p.Tapped, false, "no tap while held"); p.Tick(false, 0.1f, 0.3f); Is(p.Tapped, true, "tap");
        p.Tick(true, 1f, 0.3f); p.Tick(true, 1.31f, 0.3f); Is(p.HoldBegan && p.Holding, true, "hold"); p.Tick(false, 2f, 0.3f); Is(p.HoldEnded && !p.Tapped, true, "hold ends, no tap");
        p.Tick(true, 3f, 0.3f); p.Drop(); p.Tick(false, 3.1f, 0.3f); Is(p.Tapped || p.HoldEnded, false, "dropped");
        p.Tick(true, 4f, 0.3f); p.Tick(false, 4.1f, 0.3f); Is(p.Tapped, true, "works again after a drop");
        Console.WriteLine(bad == 0 ? "ok " + all + " checks" : bad + " of " + all + " failed");
        return bad;
    }
}
