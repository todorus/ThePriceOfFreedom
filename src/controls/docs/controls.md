# Controls

The start menu, the dialog and the city map can be played with the mouse, the keyboard or a controller. The game
tells which of them the player uses, and shows input instructions to match.

## Bindings

The actions are in the project settings' input map (*Project → Project Settings → Input Map*).

| Action | Keyboard | Controller | Used for |
| --- | --- | --- | --- |
| `Up` | W, ↑ | left stick up, D-pad up | the previous button or slider in a menu or dialog; the previous option in the map's list; the bike |
| `Down` | S, ↓ | left stick down, D-pad down | the next button or slider; the next option in the map's list; the bike |
| `Left` | A, ← | left stick left, D-pad left | a focused slider one step down; the previous option in the map's list, as `Up`; the bike |
| `Right` | D, → | left stick right, D-pad right | a focused slider one step up; the next option in the map's list, as `Down`; the bike |
| `Accelerate` | — | right trigger | the bike: speeds up, whatever the direction of travel |
| `Brake` | — | left trigger | the bike: slows down, whatever the direction of travel |
| `ui_accept` | Enter, keypad Enter, Space | A | presses the focused button; picks the selected option on the map; in the dialog, with no button focused, a tap shows the line whole and a hold fast-forwards (so does the left mouse button) |
| `pause` | Esc | Options (Start) | pauses and resumes the story and the drive ([pause-menu.md](../../menu/docs/pause-menu.md)) |
| `ui_cancel` | Esc | B | closes the options screen; resumes from the pause menu |
| `debug_skip` | Tab | Back | debug builds only: in the dialog, skips to the next options on the map or the end; in a drive, arrives at once |

`ui_accept` is Godot's own action with the controller's A added, and `ui_cancel` with the controller's B added; their
keys are Godot's defaults. Esc is both `pause` and `ui_cancel`: on the options screen over the pause menu it goes back
to the menu, because the screen takes `ui_cancel` first.

## Menus and dialogs

A menu or dialog is a column of buttons (and, in the options screen, sliders), and the focused one is the one selected. `FocusNavigationNode`
(`nodes/`) moves the focus up and down with `Up` and `Down`. It is the `FocusNavigation` autoload, so it serves
every scene without wiring.

- Each push moves one step, to the neighbour Godot's own arrow-key navigation would pick, so focus neighbours set in
  a scene are respected. At either end of the column the focus stays.
- Godot's own navigation counts every stick motion event as a press, so a push of the stick would skip several
  buttons. The node reads the actions once per frame instead, and marks their events handled while it navigates, so
  Godot does not move the focus a second time.
- A focused slider moves one step (its **Step**, else a twentieth of its range) per push of `Left` or `Right`, read
  once per frame in the same way, and those events are marked handled so the slider does not step a second time.
- It navigates only while a button or a slider has the focus, so a text field keeps its keys, and the actions reach the rest of
  the game (the bike, the map) whenever no button is in use.
- If the focus was lost, for example to a mouse click beside the menu, the first push gives it back to the button
  that last had it, as long as it is still shown.
- `ui_accept` presses the focused button; that is Godot's own behaviour.

Something has to have the focus first:

- **Start menu** (`scenes/start_menu.tscn`): `Menu/Buttons/Start.ready` is connected to `Start.grab_focus`, so the
  menu opens with **Start** selected. A menu added later needs the same connection on its first button.
- **Dialog**: `DialogColumnNode` focuses the first choice as it shows them (see
  [dialog-view.md](../../dialog/docs/dialog-view.md)).

## The city map

On the map the selection is not the GUI's focus but the conversations and missions the story offers there.
`LocationMarkersNode` reads them while the story offers options:
- Every option is listed in the top left of the screen, grouped by location.
- `Up` or `Left` and `Down` or `Right` select the previous and next option in that list (`MapFocus.StepOption`),
  wrapping around, from the option pointed at, by the keys or the mouse.

Nothing is selected when the offer arrives. The selected option is pointed at, so its icon and location light up and
its journey is drawn, and `ui_accept` picks it. See
[city-map-game.md](../../roads/docs/city-map-game.md#without-a-mouse).

No button has the focus while the map is in use, and the option icons and rows never take it, so `FocusNavigation` leaves
these actions alone.

## Input scheme

The game tells whether the player uses the keyboard and mouse or a controller, so it can show the matching input
instructions. `InputSchemeDetectorNode` (`nodes/`) is the `InputSchemeDetector` autoload, so it sees every input from the
start menu on, and the event bus finds it there like any other participant.

- Every input event is classified (`InputScheme`, `models/`):
  - **`KeyboardMouse`**: keys, mouse buttons, mouse motion and trackpad gestures.
  - **`Controller`**: controller buttons, and sticks and triggers pushed at least `InputSchemeTracker.AxisThreshold`
    (0.5). A resting stick drifts, and a controller lying on the desk must not take the scheme from the keyboard.
  - Anything else, such as touch or an action fired by code, is ignored.
- `InputSchemeTracker` keeps the scheme of the latest input. Only a different scheme is a change. On a change the
  detector publishes `InputSchemeChangedEvent(Scheme)`, so telemetry shows a row when the player picks up the
  controller, not one for every stick motion.
- `InputSchemeRequestedEvent` asks the detector to republish. It answers every request with an
  `InputSchemeChangedEvent` carrying the latest scheme, so a display in a newly loaded scene catches up. Before any input
  that scheme is `Unknown`, and a display does nothing on it: a real scheme follows with the first input.
- The detector never marks input handled. It comes after `FocusNavigation` in the autoloads, and `_Input` runs in reverse
  tree order, so it sees `Up` and `Down` before `FocusNavigation` marks them handled.

## Input instructions

An input instruction tells the player how to play a part of the game with the scheme they use. Every scheme has its
own instruction, a scene with a `Control` root that a designer lays out. `InputInstructionsNode` (`nodes/`), a
`CanvasLayer`, decides which one shows:

- Both instructions start hidden. Once the bus has set the node up, it asks the detector for the scheme
  (`InputSchemeRequestedEvent`). It does not guess one in the meantime.
- On every `InputSchemeChangedEvent` it shows the matching instruction and hides the other, through its signals
  `KeyboardMouseVisibilityChanged(bool)` and `ControllerVisibilityChanged(bool)`. On `Unknown` it does nothing.
- It is a bus participant, so a scene loaded by the scene switcher needs no wiring to the bus. The signal connections
  may be deferred.
- A screen that can be played mirrored tells it with `OnMirroredChanged(bool)`, and it passes that on to both
  instructions, shown or not, with `MirroredChanged(bool)`. Each instruction's root is an `InputInstructionNode`
  (`nodes/`), which passes it on again inside its own scene to the icons that change: `MirroredTextureNode`s
  (blipsblops `util/`), each showing its `MirroredTexture` while mirrored, or its own texture flipped when it has none.
  Every scene is wired from inside, so no connection reaches into an instance.

**Driving.** `scenes/driving_input_instructions.tscn` shows the driving instructions in the top-left corner, and
`scenes/driving/driving.tscn` instances it as `InputInstructions`. Its instructions are
`scenes/input_instructions/driving_keyboard_mouse.tscn` and `scenes/input_instructions/driving_controller.tscn`. For now
each is a placeholder label (`keyboard + mouse`, `controller`): replace their contents to design the real instructions,
and keep the root a `Control`. Played on its own (F6), the driving scene has no bus, so no instruction shows.

On a drive to the left the left arrow and the stick pushed left accelerate, and the right ones brake, so the driving
root's `MirroredChanged` mirrors the instructions ([driving.md](../../driving/docs/driving.md#how-it-works),
*Direction*). Both instructions' roots are `InputInstructionNode`s. In the keyboard's, the `Left` and `Right` keys of
`Accelerate` and `Brake` are `MirroredTextureNode`s whose `MirroredTexture` is the key filled or outlined the other
way: mirrored, `Accelerate` shows the left arrow filled and `Brake` the right one. In the controller's, `Accelerate/Icon`
and `Brake/Icon` swap the stick pushed left and right. `Steer` looks the same either way and does not mirror. To change
what an icon shows mirrored, set its `MirroredTexture`.

**Instructions for another part of the game:**
1. Create a scene per scheme, each with a `Control` root.
2. Create a scene with a `CanvasLayer` root and attach `InputInstructionsNode.cs`. Instance both instructions under it,
   positioned where they should show, and turn both instances' `visible` off.
3. Connect `KeyboardMouseVisibilityChanged(bool visible)` → the keyboard and mouse instruction's `set_visible`, and
   `ControllerVisibilityChanged(bool visible)` → the controller instruction's `set_visible`.
4. Instance that scene in the scene that shows it. Nothing else needs connecting.
5. If the screen can be mirrored: give each instruction's root `InputInstructionNode.cs`, make the icons that change
   `MirroredTextureNode`s with their `MirroredTexture`, and connect, inside each instruction, its `MirroredChanged` →
   every such icon's `OnMirroredChanged`; in the scene of step 2, `MirroredChanged` → both instructions'
   `OnMirroredChanged`; and wherever the scene is instanced, whatever knows the screen is mirrored →
   `OnMirroredChanged` of its root.
