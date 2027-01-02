# Gamepad Overhaul

A Nuclear Option mod that makes the whole game playable on a gamepad, without reaching for the mouse or keyboard: picking targets, the big map, target filters, choosing and arming an aircraft, and every menu.

![Picking targets on the map with a crosshair](docs/map.jpg)

## What it does

- **Map with a crosshair.** The right stick moves the map under it and it settles on units nearby, with the name of the player who flies them in multiplayer. X targets, A selects airfields and your own units and sends them, D-pad left and right step from enemy to enemy.
- **Picking targets by looking.** In the cockpit the view slows down near a unit and settles on it, and the icon of the one you would take lights up.
- **Filter wheel.** Hold D-pad up, point, let go: all, air defence, vehicles, aircraft, buildings or ships. The same in flight and on the map. Change the filters and icons to your own, and put the wheel where you want it.
- **All menus.** A frame moves over everything a mouse could click, from the main menu to weapons, fuel and cargo. A presses, B goes back; on a PlayStation pad Cross and Circle.
- **Double tap and hold** on every button, with functions of your choice.
- **Orders, nozzles and tilting wings** from the gamepad.
- **Settings page in the game,** and your own buttons in the game's controls screen.

It stands in for the mouse and keyboard and presses the game's own buttons. It adds no weapons or rules of its own.

| | |
|---|---|
| ![Filter wheel in flight](docs/filter-wheel.jpg) | ![The icon looked at is lit up](docs/cockpit.jpg) |
| ![Your own filters on the wheel](docs/presets.jpg) | ![Moving the wheel over the HUD](docs/position.jpg) |
| ![Double tap and hold on any button](docs/binds.jpg) | ![The weapon wheel, the game's and the mod's](docs/wheels.jpg) |
| ![Arming an aircraft](docs/arming.jpg) | ![Mission list](docs/missions.jpg) |

## Good to know

- Made for an **Xbox pad**. **Nintendo and PlayStation pads** work through Steam: the game and this mod show the buttons of the pad Steam says you hold. The tables below name the buttons of an Xbox pad. Flown with a real Switch Pro Controller; PlayStation pads only with a simulated one.
- **On a Nintendo pad every button does what the one in the same place does on an Xbox pad**, so X in the tables is the left one, marked Y. Only in menus and panels A (right) presses and B (below) goes back, as in other games there. If you would rather go by the letters, untick *Swap A/B and X/Y (Nintendo)* in the settings. Do the same if you have switched off Use Nintendo Button Layout in Steam, which already moves them.
- **Multiplayer has not been tested.** Moving the mouse always gives the controls back to the mouse.
- The mission editor is left to the mouse, and text boxes need a keyboard.

## Install

Needs BepInEx 5. Download [`GamepadOverhaul.dll`](https://github.com/RAGessler/GamepadOverhaul/releases/latest/download/GamepadOverhaul.dll) and put it in `Nuclear Option\BepInEx\plugins\GamepadOverhaul\`.

## Buttons

| Button | Flying | Big map | Panels beside the map |
|---|---|---|---|
| D-pad left | hold: the game's wheel menu | previous enemy | move |
| D-pad right | tap: next weapon, hold: weapon wheel, as in the game | next enemy | move |
| D-pad up | tap: countermeasure type, hold: filter wheel | tap: zoom in a step, hold: filter wheel | move |
| D-pad down | gear | zoom out a step, goes on while held | move |
| Right stick | look | move the map under the crosshair | |
| X (Select) | target what you look at, as in the game | target the marked unit | |
| A | fires | select the marked airfield or unit of your own; with units selected: send them, hold: halt or release them | press, hold on a filter: only this one |
| B (Cancel) | drop target | drop target | back to the map |
| Right stick click | as in the game; held in: LB / RB turn nozzles or wings, or set the Ibis's fans |  step into the panels | back to the map |
| Left stick click (Map) | open the map | close it | close it |

Stick and countermeasures keep working with the map open. The trigger does not: nothing fires there while the game's Weapon Safety Lock is on, and a button pressed in a menu does nothing in flight until it has been let go.

- The filter wheel: hold D-pad up, in flight or on the map, point with the right stick, let go of the D-pad to set. Letting go without pointing cancels, and in flight B does too.
- **How the wheels are pointed at** is the same for the weapon wheel, the aircraft wheel and the filter wheel. *Wheel Selection* under Settings, Gamepad has two ways. *Flick Stick*, the normal one: move the stick once, the choice stays when you let the stick go, and B closes the wheel without choosing. *Hold Stick*, as the game does it without the mod: keep the stick on a slice until you let go of the button; back in the middle nothing is chosen.
- Clockwise from the top, unless you change them: All, Air defence, Vehicles, Aircraft, Buildings, Ships. All but the first are enemies only. It is meant for a quick change in flight; anything finer is set with the game's own filter buttons beside the map.
- **Easier to read:** the game's two wheels and the filter wheel are a little larger and less see-through, all three alike. The weapon wheel shows the short name of each weapon, and the one in use is yellow. *Wheel Size* under Settings, Gamepad sets how large, *High Contrast Wheels* switches it off.
- **Your own filters on the wheel:** Settings, Gamepad, *Filter Wheel Presets*. Pick a slice on the left and switch the game's filter buttons on the right on or off. The wheel beside the slices shows how it will look. They are all there from the game's target selection: sides, types, kinds of vehicle, *Lased Only* and *Follow HUD*, which goes by the HUD mode and changes with it. Every slice but All can be changed, and up to two can be added. *Change Icon* gives the slice another of the game's icons, or its name instead of one. A slice is named after what it lets through, such as "AAA, R SAM". *Reset Slice* brings back the usual one, *Remove Slice* takes away one you added.
- **Place of the wheel in flight:** Settings, Gamepad, *Filter Wheel Position*. In flight it shows your own HUD with the wheel on it, without an aircraft a drawn example. The left stick moves the wheel, the D-pad in small steps, Y puts it back; with the mouse, drag it. On the map it opens at the crosshair.
- To switch a filter off in flight, hold D-pad up, push the right stick up to All and let go of the D-pad. If you put the filter wheel on a button that has nothing of the game's, a tap on it goes from the filter to All and back to the last filter.
- Filters press the game's own filter buttons. They decide what can be targeted, on the map and in the cockpit view, and the game drops targets a filter hides. Which symbols the HUD draws is up to the game's HUD mode, not to these filters.
- The wheel only presses those buttons, so a filter does the same as with a mouse. "Air defence" is the game's AAA, IR SAM, R SAM, RDR and UGV. The Hexhound SAM is a UGV to the game, and the other UGVs come along, because that button takes all or none. A SAM, gun or radar station in a fixed position is a building to the game and needs its BLD button. Right stick click on the map steps into the panels, where every single filter can be switched.
- Without an aircraft, the map picks airfields: D-pad left/right steps through them, A selects one, A again opens the aircraft menu. X only targets units and leaves airfields alone.
- In the cockpit view the look slows down near a unit, and the target button takes the one nearest to the middle of the view. The game's own icon of that one is brighter and a little larger (`HighlightTheClosest`). Only on a gamepad.
- Let go of the right stick beside a unit and the view settles on it, as the crosshair does on the map. It does not stay on it while you fly: following a target is the game's own right stick click. `SnapToUnits` under "Cockpit view" sets from how far, 0 is off.
- Menus and pop-ups always have a button selected, never one that quits, restarts or sells if there is another.
- After a press the frame stays where it is, also on tabs, mission types and missions. It only moves by itself into a window that opens in front.
- B presses whatever leads back on the screen: Back, Cancel, Close, Return, a cross, or the only button of a message. The frame then goes back to where you came from. B never leaves a mission or quits the game.
- Up and down stay in a column, left and right change it, and each column remembers where you were. On the mission screen, right of a mission is Start Mission, Y starts the one you are on from anywhere in the list, and a click of the right stick opens Customize Mission for the one you are on.
- To take a group on the map, press X again and again: the mark goes on to the nearest unit that is not a target yet, and the map stays where it is.
- **Orders:** A selects a marked unit of your own that takes orders. With units selected, A sends them to the crosshair, as a right click does, and A held halts ground vehicles or releases them. Halting drops their order, as in the game: released, they need a new one to go on to the old place. Until then some stay where they are and others go their own way. In flight, A right on top of another unit of yours adds it instead; the hints say which it will be. It makes no difference whether you had enemies targeted before.
- **Nozzles, wings and the Ibis's fans:** hold the right stick in, and LB / RB move them instead of the throttle. The game has its own limits: the FS-20 locks its nozzles forward at speed, the VL-49 tilts its wings by itself while flight assist is on, and the UH-90 brings its fans back to its own setting while flight assist is on.
- Once the stick is let go, the crosshair is drawn to a unit close by. `SnapToUnits` sets how strongly, 0 is off.
- Moving the mouse gives the map back to the mouse.

## Changing the buttons

In the game: Settings, Controls, Edit Control Bindings. Gamepad Overhaul is the first group in the list, and the buttons are set and saved there like the game's own. It can be done with the gamepad: A on a button, A on Replace, let go of everything, then press the new button.

- The list opens on the gamepad you are holding.
- These buttons share with the game's on purpose, because they count on the map and in menus, so the game does not ask whether to replace what is there. In flight only the filter wheel and the nozzles count.
- On the map the filter wheel shares its button with zooming in: a tap is the one, holding it the other. It can share with the other map buttons in the same way.
- Moving through menus is always the D-pad and the left stick. Moving the map is the right stick.
- The filter wheel in flight and the one on the map are two rows in that list, so they can be on different buttons or on the same one.
- **Coming from 0.9.1 or older:** the filter wheel in flight and the game's wheel menu change places, so the game's is back on D-pad left. Only if both were on their usual buttons; what you set yourself stays.
- Menus and panels are on A and B while Select and Back are where they usually are. Move one of them, and menus go by your buttons.
- Restore Defaults in that list also brings back this mod's usual buttons.
- Without the mod the game's own controls stay as they are. If you open and close that list without it, this mod's buttons are forgotten and start on their usual places again.

## Double tap and hold

Settings, Gamepad, *Extra Button Binds*. Pick a button on the left and choose on the right what a double tap and a hold do. There are the functions of the game's own controls screen, from gear, radar and lights to throttle, zoom, views and slow motion, the wheels and the target filters. Not in the list: Fire and Pause, chat, which needs a keyboard, steering and looking around, which need a stick, and what only the map, the mission editor or debugging uses. Nothing is set at first.

- The filters in the list are the ones on your filter wheel, such as *Filter Wheel: VEHICLES*. The bind sets that filter at once, and the same press again shows all targets. For another filter, put it on the wheel first, under *Filter Wheel Presets*. If you change a slice, its bind changes with it. The game's message list on the HUD says what the filter is now.
- They count in flight. On the map and in menus the buttons do what they always do there.
- On a button with a double tap, a single tap waits a moment for the second one. *Double Tap Time* sets how long. A button with only a hold does not wait.
- How long a hold takes is the game's *Button Hold Delay*, for these, the wheels, the nozzles and the map. Only halting units on the map takes at least 0.4 seconds.
- A hold set here takes the place of what holding that button does otherwise, such as the filter wheel on D-pad up. That can go on another button here.
- Throttle, rudder, brakes and countermeasures act for as long as their button is down, so there is no hold there, and the first tap of a double tap still acts. 
- The buttons for Fire and Pause are reserved and take no extras. These rules go with the function, whatever button you have it on.
- *Default* in the list for a hold is what the game has there, such as *Select Targets in View* on the target button. It stays as long as you choose nothing else. With a double tap on the target button, two quick taps no longer take two targets.
- **Touchpad of a PlayStation controller:** up to three more buttons, pressed on its left, in its middle or on its right, each with a tap, a double tap and a hold. With nothing set for the middle, the left and right halves share it. The mod reads the presses from the controller itself. Steam's own layouts have the touchpad send Back (Create or Share) from its left half and Start (Options) from its right: where you have given that part something to do, the mod takes those out, so only your bind happens. **Not tested with a real controller yet.** If Steam has the touchpad set to anything else, it does that as well.

## Choosing and arming an aircraft

A frame moves over everything a mouse could click. What is framed counts as pointed at, so weapon details and hints show as they do under a mouse.

| Button | Aircraft menu |
|---|---|
| D-pad or left stick | move the frame |
| A on a slider | adjust it: left/right fine (1 percent for fuel, faster when held), LB / RB in tens, A done, B puts it back |
| A | press, or take what is framed in a list |
| B | one step back: list, cargo or donate window, then the map |
| LB / RB | previous / next aircraft; in a long list or the cargo list, jump by eight |
| Right stick | turn the aircraft; click on an aircraft button: show or hide its figures (rank, owned, supply) |
| Y | fly now, from anywhere in the menu; without the aircraft it goes to getting it first and never pays by itself; in the donate window it donates what is set, or the ground forces you are on |

The frame moves in rows: airfields, getting the aircraft, the aircraft, weapons and fuel, BACK and FLY. Left and right stay in a row, up and down go to the next one and back to the place you left there. LB / RB take the frame along on the aircraft, and on a weapon it stays among the weapons. After getting an aircraft it goes to the first weapon.

If the game says that all hangars are in use, A or B puts the message away.

With custom cargo chosen, the frame goes on to Manage Cargo. The weapon list is the small arrow to the right of it then.

All other menus work the same way: main menu, pause menu, settings, mission list and pop-ups. In the list of players A opens what a right click does: Steam profile, mute, block and, where you may, kick.

Works with the cargo window of Cargo Manager Plus. To change the drop order, hold A on a box in the hold, move it with the D-pad or left stick and let go. B cancels, a short press removes the unit. One thing there still needs a keyboard: typing in the search box.

## Settings

In the game: Settings, **Gamepad**, with the gamepad or the mouse. What matters on a gamepad is all there, the game's own settings for it included: map and view sensitivity, target slowdown and snap, button icons, button prompts, text scaling, how the wheels look and are pointed at, the place of the filter wheel and the extra binds. *Restore Mod Defaults* also brings back the usual filters on the wheel and takes away added slices and extra binds.

These are the game's own settings, not copies. Change them here or on the game's page, it is the same setting: *View Motion Sensitivity*, *View Smoothing*, *Invert Pitch for View Controls*, *Weapon Safety Lock on Map*, *Invert Collective Throttle*, *Button Hold Delay* and *Radial Menu*. *Restore Mod Defaults* leaves them alone.

- *Menu Navigation* is the game's Allow Controller Menu Navigation and this mod's frame in one. *Highlight Frame* is the mod's, *Game Default* leaves menus to the game, *Off* is the game's setting switched off. **New:** with it switched off on the game's page there is no frame either.
- With *Weapon Safety Lock on Map* off you can fire with the map open, if you have moved Fire to a button that does nothing else on the map, such as a trigger. On A it never fires there, as A sends units.

For a TV further away, turn up *Gamepad Text Scaling*. It is about this mod's text; the one for the HUD is on the game's HUD page. The buttons themselves are set in the game's list, as described above; *Open Control Bindings Menu* under *Extra Button Binds* opens it too.

This mod's settings are also in `BepInEx/config/ragessler.gamepadoverhaul.cfg`:

| Setting | Normal | What it does |
|---|---|---|
| `GamepadMap`, `GamepadMenus`, `Orders` | true | Turn off the map, the menus or orders to units |
| `MoveSpeed` | 1 | How fast the stick moves the map |
| `SlowOverUnits` | 0.6 | How much the map and the view slow down near a unit, set for each. 0: off |
| `SnapToUnits` | 0.7 | How strongly the map and the view settle on a unit, set for each. 0: off |
| `ButtonPictures` | Auto | Whose buttons to show. Auto: the pad Steam says you hold |
| `NintendoButtons` | SamePlaces | SameLetters: go by the letters on a Nintendo pad |
| `AcceptWithA` | true | What presses things in menus and panels: A on Xbox, Cross on PlayStation, A on Nintendo. Off: X (Square, the left button), as up to 0.11.0. In the game: *Accept with A or Cross* |
| `HighlightTheClosest` | true | Light up the icon of the unit you would target |
| `TakeTheClosest` | true | Target what you look at. Off: the game's own choice |
| `FilterWheel`, `NozzlesOnRightStick` | true | The filter wheel in flight, and nozzles on the right stick |
| `WheelSelection` | Flick | Flick: move the stick once. Hold: the stick stays on a slice, as in the game. For all three wheels |
| `ClearWheels`, `WheelSize` | true, 1.25 | Easier to read wheels, and how large they are against the game's |
| `DPadUpDoubleTap`, `DPadUpHold` and so on | | The extra binds, one pair for each button. `TouchpadLeftTap`, `TouchpadCenterTap` and `TouchpadRightTap` as well |
| `DoubleTapTime` | 0.25 | How soon the second tap has to come, in seconds |
| `Horizontal`, `Vertical` | 0.8, 0 | Where the filter wheel opens in flight, from -1 (left, bottom) to 1 (right, top) |
| `Slice2` to `Slice8` | | The filters on the wheel, clockwise after All, the last two empty unless you add them: a name of your choice, a colon, and the game's buttons that are on, such as `SAMS: ENEMY, GND, IR SAM, R SAM`. With no kind of vehicle named, all of them are on |
| `Slice2Icon` to `Slice8Icon` | auto | Their icons: `auto`, `name` or one of the names listed in the file |
| `ShowButtonHints` | true | What the buttons do, on the map and in the menus |
| `TextSize` | 1 | Size of the mod's text |

## Build

`build.ps1` builds `dist\GamepadOverhaul.dll` against your own copy of the game (`-Game <folder>` for another place) and runs the tests first. No Unity and no .NET SDK needed.
