# Pause menu

The story (the city map, `scenes/city_map.tscn`) and the drive (`scenes/driving/driving.tscn`) can be paused. The
`pause` action, Esc or the controller's Options button, stops the game and shows three buttons:

- **Resume** hides the menu and lets the game run on. So do `pause` again and `ui_cancel` (Esc, controller B).
- **Options** shows the options screen ([options.md](../../options/docs/options.md#the-options-screen)) in place of the
  buttons. Its Back button, Esc and B go back to the menu; the controller's Options button resumes the game at once.
- **Exit to start menu** goes back to the start menu. The game stays paused until the start menu has replaced it.

## How it works

`scenes/pause_menu.tscn` is the menu. Both game scenes instance it as `PauseMenu`; it needs no other wiring, and works
in any scene the scene switcher loads.

```
PauseMenu        (CanvasLayer, layer 100, PauseMenuNode)
├── Menu         (Control, full rect)                    starts hidden
│   ├── Dim      (ColorRect)                             dims the game and blocks the mouse
│   └── Center → Buttons: Title "Paused", Resume, Options, Exit ("Exit to start menu")
└── OptionsScreen (instance of scenes/options_screen.tscn)
```

- **`PauseMenuNode`** (`nodes/`) always processes (`ProcessMode = Always`), so it hears the player while the tree is
  paused, and its children (the buttons and the options screen) work while paused too. It pauses the scene tree itself
  (`SceneTree.Paused`), so everything else in the scene stops: the bike, the traffic, the dialog, the barks, the
  engine. The city map's music has **Process Mode** `Always` and plays on ([audio.md](../../audio/docs/audio.md)).
- **What it does** follows `PauseMenu` (`models/`, pure, tested), a state machine over `Running`, `Paused`, `Options`
  and `Exiting`. Closing the options screen is only taken in `Options`, so a late `Closed`, after the game resumed
  from the options screen, changes nothing; that keeps the menu right when its connections are deferred. Once
  `Exiting`, every input is ignored.
- **Esc is two actions**: `pause` and `ui_cancel`. On the options screen, the screen takes `ui_cancel` first, because
  `_UnhandledInput` reaches the deepest node first and the screen is the menu's child; so Esc goes back to the menu.
  The controller's Options button is only `pause`, so it resumes.
- **Telemetry**: it publishes `GamePausedEvent` and `GameResumedEvent` (`events/`).
- **Focus**: Resume takes the focus when the menu opens, and Options when the screen closes. The focus the game had
  when it paused, such as a dialog choice, is given back when it resumes.
- **Lock**: a `PauseLockRequestedEvent` (`events/`), such as a failed drive's
  ([driving.md](../../driving/docs/driving.md#how-it-works), *Race outcome*), locks the menu (`PauseMenu.Lock`): from
  then on `pause` no longer opens it, for as long as the scene lasts. A menu open when it is locked can still be left.
  Every scene has its own pause menu, so the next scene's opens again. The node hears it on the bus; no wiring.
- **Exit** publishes `SceneChangeRequestedEvent` for **Start Menu Scene** (`res://scenes/start_menu.tscn`) and keeps
  the tree paused, so the scene does not run on for the frames the switch takes. The node unpauses the tree when it
  leaves it, as the old scene is freed.

### No dependency loop

The start menu holds the city map and the drive (as the scenes its buttons open), and they hold the pause menu. If the
pause menu held the start menu as a `PackedScene`, the start menu would hold itself, and Godot cannot load such a
scene. So **Start Menu Scene** is a path, as `ArrivalNode.NextScene` and `MissionNode.DrivingScene` are, and the
options screen refers to no other scene:

```
main → start_menu → options_screen
                  → credits  → credits_screen
                  → city_map → credits_screen, pause_menu → options_screen
                  → driving  → pause_menu
pause_menu     ··· "res://scenes/start_menu.tscn" (a path, not a dependency)
credits_screen ··· "res://scenes/start_menu.tscn"
```

The credits go back to the start menu the same way ([credits.md](../../credits/docs/credits.md#from-the-start-menu)).

`tests/godot/menu-verification.tscn` follows every scene's dependencies and fails on a loop, or if either menu scene
or the credits reach a game scene.

### Connections inside `pause_menu.tscn`

| Signal | Target method |
| --- | --- |
| `Resume.pressed`, `Options.pressed`, `Exit.pressed` | `PauseMenu.Resume`, `OpenOptions`, `ExitToStartMenu` |
| `PauseMenu.MenuVisibilityChanged(visible)` | `Menu.set_visible` |
| `PauseMenu.MenuOpened` | `Resume.grab_focus` |
| `PauseMenu.OptionsOpened` | `OptionsScreen.Open` |
| `PauseMenu.OptionsClosing` | `OptionsScreen.Close` |
| `PauseMenu.ReturnedFromOptions` | `Options.grab_focus` |
| `OptionsScreen.Closed` | `PauseMenu.OnOptionsClosed` |

### Pausing and the wall clock

A paused tree stops `_Process`, but not the wall clock. Two nodes that time with it take the pause into account:

- `ArrivalNode` counts the arrival's time from frame to frame, and restarts its count when the game is unpaused, so a
  pause during the arrival's slow-down and fade does not skip it.
- `DrivingNode` does not measure the first frame after a pause, so a pause is not reported as a `FrameHitchEvent`.

## Adding it to another scene

Instance `scenes/pause_menu.tscn` in the scene. Nothing needs connecting. If the scene has music that should play on
during the pause, give its player **Process Mode** `Always`.
