# Couch Pilot

Pick targets in Nuclear Option with a gamepad, without reaching for the mouse. Version 0.2.0, not released.

| Button | Flying | Big map | Panels beside the map |
|---|---|---|---|
| D-pad left | tap: next new contact, hold: the game's wheel menu | tap: previous enemy, hold: filter wheel | move |
| D-pad right | the game's weapon button | next enemy | move |
| D-pad up/down | as in the game | zoom | move |
| Right stick | look | move the map under the crosshair | |
| X (Select) | as in the game | target the marked unit | press, hold on a filter: only this one |
| B (Cancel) | drop target | drop target | back to the map |
| Right stick click | as in the game | step into the panels | back to the map |
| Left stick click (Map) | open the map | close it | close it |

Stick, trigger, fire and countermeasures keep working with the map open.

- The contact button replaces your targets, because one trigger pull fires at every target there is. `KeepOtherTargets` changes that.
- New contacts are listed by danger: what can reach you first, the harmless last. Only what your side has spotted is shown.
- Filters are the game's own. They hold on the HUD too, and the game drops targets a filter hides.
- Without an aircraft, the map picks airfields: D-pad left/right steps through them, X selects one, X again opens the aircraft menu.
- In the cockpit view the look slows down near a unit, and the target button takes the one nearest to the middle of the view. Only on a gamepad.
- Menus and pop-ups always have a button selected, never one that quits, restarts or sells if there is another.
- Moving the mouse gives the map back to the mouse.

Ideas not built are in [DESIGN-IDEAS.md](DESIGN-IDEAS.md).

Settings: `BepInEx/config/ragessler.couchpilot.cfg`. For a TV further away, turn up `TextSize`.

Build: `build.ps1` (add `-Game <folder>`). It runs the tests first.
