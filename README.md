# Couch Pilot

Pick targets in Nuclear Option with a gamepad, without reaching for the mouse. Version 0.7.0, not released.

| Button | Flying | Big map | Panels beside the map |
|---|---|---|---|
| D-pad left | the game's wheel menu | tap: previous enemy, hold: filter wheel | move |
| D-pad right | the game's weapon button | next enemy | move |
| D-pad up | tap: countermeasure type, hold: filter wheel | zoom in | move |
| D-pad down | gear | zoom out | move |
| Right stick | look | move the map under the crosshair | |
| X (Select) | target what you look at, as in the game | target the marked unit | press, hold on a filter: only this one |
| A | fires | with own units selected: send them, hold: halt them | |
| B (Cancel) | drop target | drop target | back to the map |
| Right stick click | as in the game; held in: LB / RB turn nozzles or wings |  step into the panels | back to the map |
| Left stick click (Map) | open the map | close it | close it |

Stick and countermeasures keep working with the map open. The trigger does not: nothing fires there, and a button pressed in a menu does nothing in flight until it has been let go.

- The filter wheel in flight: hold D-pad up, point with the right stick, let go of the D-pad to set. B cancels, and so does letting go without pointing.
- Filters are the game's own. They hold on the HUD too, and the game drops targets a filter hides.
- Without an aircraft, the map picks airfields: D-pad left/right steps through them, X selects one, X again opens the aircraft menu.
- In the cockpit view the look slows down near a unit, and the target button takes the one nearest to the middle of the view. Only on a gamepad.
- Menus and pop-ups always have a button selected, never one that quits, restarts or sells if there is another.
- To take a group on the map, press X again and again: the mark goes on to the nearest unit that is not a target yet, and the map stays where it is.
- **Orders:** with units of your own side selected (X), A sends them to the crosshair, as a right click does. A held makes ground vehicles halt or go on.
- **Nozzles and wings:** hold the right stick in, and LB / RB turn them instead of the throttle. The game has its own limits: the FS-20 locks its nozzles forward at speed, and the VL-49 tilts its wings by itself while flight assist is on.
- The map opens as far zoomed in as it was when it was closed (`RememberZoom`). The game starts over each time.
- Once the stick is let go, the crosshair is drawn to a unit close by. `SnapToUnits` sets how strongly, 0 is off.
- Moving the mouse gives the map back to the mouse.

## Choosing and arming an aircraft

A frame moves over everything a mouse could click. What is framed counts as pointed at, so weapon details and hints show as they do under a mouse.

| Button | Aircraft menu |
|---|---|
| D-pad or left stick | move the frame |
| X on a slider | adjust it: left/right fine (1 percent for fuel, faster when held), LB / RB in tens, X done, B puts it back |
| X | press, or take what is framed in a list |
| B | one step back: list, cargo or donate window, then the map |
| LB / RB | previous / next aircraft; in a long list or the cargo list, jump by eight |
| Right stick | turn the aircraft; click on an aircraft button: show or hide its figures (rank, owned, supply) |
| Y | to Fly, or to getting the aircraft first |

All other menus work the same way: main menu, pause menu, settings, mission list and pop-ups.

Works with the cargo window of Cargo Manager Plus. To change the drop order, hold X on a box in the hold, move it with the D-pad or left stick and let go. B cancels, a short press removes the unit. One thing there still needs a keyboard: typing in the search box.

Ideas not built are in [DESIGN-IDEAS.md](DESIGN-IDEAS.md).

Settings: `BepInEx/config/ragessler.couchpilot.cfg`. For a TV further away, turn up `TextSize`.

Build: `build.ps1` (add `-Game <folder>`). It runs the tests first.
