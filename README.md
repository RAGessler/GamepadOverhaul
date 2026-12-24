# Couch Pilot

Pick targets in Nuclear Option with a gamepad, without reaching for the mouse. Version 0.4.1, not released.

| Button | Flying | Big map | Panels beside the map |
|---|---|---|---|
| D-pad left | the game's wheel menu | tap: previous enemy, hold: filter wheel | move |
| D-pad right | the game's weapon button | next enemy | move |
| D-pad up | tap: countermeasure type, hold: filter wheel | zoom in | move |
| D-pad down | gear | zoom out | move |
| Right stick | look | move the map under the crosshair | |
| X (Select) | as in the game | target the marked unit | press, hold on a filter: only this one |
| B (Cancel) | drop target | drop target | back to the map |
| Right stick click | as in the game | step into the panels | back to the map |
| Left stick click (Map) | open the map | close it | close it |

Stick, trigger, fire and countermeasures keep working with the map open.

- The filter wheel in flight: hold D-pad up, point with the right stick, let go of the D-pad to set. B cancels, and so does letting go without pointing.
- Filters are the game's own. They hold on the HUD too, and the game drops targets a filter hides.
- Without an aircraft, the map picks airfields: D-pad left/right steps through them, X selects one, X again opens the aircraft menu.
- In the cockpit view the look slows down near a unit, and the target button takes the one nearest to the middle of the view. Only on a gamepad.
- Menus and pop-ups always have a button selected, never one that quits, restarts or sells if there is another.
- Moving the mouse gives the map back to the mouse.

## Choosing and arming an aircraft

A frame moves over everything a mouse could click. What is framed counts as pointed at, so weapon details and hints show as they do under a mouse.

| Button | Aircraft menu |
|---|---|
| D-pad or left stick | move the frame; left/right on the fuel slider sets it |
| A | press, or take what is framed in a list |
| B | one step back: list, cargo or donate window, then the map |
| LB / RB | previous / next aircraft; in a long list or the cargo list, jump by eight |
| Right stick | turn the aircraft |
| Y | to Fly, or to getting the aircraft first |

Works with the cargo window of Cargo Manager Plus. Two things there still need a mouse: typing in the search box and dragging boxes to change the drop order.

Ideas not built are in [DESIGN-IDEAS.md](DESIGN-IDEAS.md).

Settings: `BepInEx/config/ragessler.couchpilot.cfg`. For a TV further away, turn up `TextSize`.

Build: `build.ps1` (add `-Game <folder>`). It runs the tests first.
