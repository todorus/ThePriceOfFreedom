# Start menu

The start menu (`scenes/start_menu.tscn`) opens the game's scenes, one `SceneChangeButtonNode` per button (see
[scene-switching.md](../../../addons/blipsblops/scenes/docs/scene-switching.md)). It can be played with the mouse, the keys or a controller: up and down move through the buttons and Enter, Space
or A presses one (see [controls.md](../../controls/docs/controls.md)). Its **Continue** and **New game** buttons go on
from the save game or start the story afresh (see [Continue and new game](#continue-and-new-game)). Its **Options** button opens the options screen (see [Options](#options)), its **Credits** button
the credits (see [Credits](#credits)), and its **Quit** button closes the game (see [Quit](#quit)). In the top right
corner, the dev tools show in debug builds only (see [Dev tools](#dev-tools)); one of them lets writers import a
story they exported from inky, to test it in the game (see
[Testing a story in the game](../../story/docs/ink-integration.md#testing-a-story-in-the-game)).

The menu opens with its first enabled button focused, so it can be played with the keys or a controller at once:
**Continue** when there is a save game, **New game** when there is none (see [Hookup](#hookup)).

## Continue and new game

The first two buttons play the city map's story with the one save game ([save-game.md](../../savegame/docs/save-game.md)):

```
BG                 (TextureRect)                   the menu's background picture
Title              (Label)                         the game's title, top left
Menu/Buttons       (MarginContainer/VBoxContainer) bottom left
├── Continue       (Button, ContinueButtonNode)    Scene = city map; starts disabled
├── Start          (Button, NewGameButtonNode)     "New game"; Scene = city map
├── Options, Credits
└── Quit           (Button, QuitButtonNode)        "Quit"
DevTools           (VBoxContainer, DevToolsNode)   top right; debug builds only
├── Label          "Dev tools"
├── Driving …
├── ClearSave      (Button, ClearSaveButtonNode)   "Clear save"
└── StoryImport …
NewGameConfirm (ConfirmationDialog, scenes/new_game_confirm.tscn)   "Starting a new game replaces your saved game."
```

- **Continue** is greyed out while there is no save game: it sets its own `Disabled` from the `SaveGameStatusEvent`
  the `SaveGame` autoload publishes, and from `SetBusy`. With a save game it takes the focus when the menu opens.
  Pressed, it asks for `SaveGameContinueRequestedEvent` and opens the city map on `SaveGameContinuedEvent`.
- **New game** without a save game starts at once. With one, it raises `ConfirmationRequested`, which pops up
  `NewGameConfirm`; **Start new game** (`confirmed`) calls `Start.Confirm`, Cancel gives the focus back to the button.
  It asks for `SaveGameNewRequestedEvent` and opens the city map on `SaveGameNewStartedEvent`.
- **Clear save**, in the [dev tools](#dev-tools), deletes the save game (`SaveGameClearRequestedEvent`). The dev
  tools container hides it in a release export, where it also stays disabled (`OS.IsDebugBuild()`), and it is greyed
  out while there is no save game.
- Each waits for one answer at a time, by its request id. A `SaveGameFailedEvent` (such as a save file that cannot
  be read) is shown in the import's toast; so is "The saved game is cleared."

Connections in `scenes/start_menu.tscn`:

- `Menu/Buttons/Start.ConfirmationRequested` → `NewGameConfirm.popup_centered`
- `NewGameConfirm.confirmed` → `Menu/Buttons/Start.Confirm`; `NewGameConfirm.canceled` →
  `Menu/Buttons/Start.grab_focus`
- `DevTools/StoryImport.Busy(busy)` → `SetBusy` on `Continue` and `ClearSave` (never
  `set_disabled`, which would enable them without a save game), and `set_disabled` on `Start`, as for the other buttons
- `ToastShown(message)` of `Start`, `Continue` and `ClearSave` →
  `DevTools/StoryImport/Overlay/Toast.ShowMessage`

## Importing a story

`scenes/story_import.tscn` holds the import. It goes in the menu's dev tools.

```
StoryImport      (VBoxContainer, StoryImportNode)   CityMap = res://scenes/city_map.tscn
├── Import       (Button)                           "Import ink JSON…"
├── FileDialog   (FileDialog)                       open one *.json from the file system, native dialog
└── Overlay      (CanvasLayer, layer 10)
    ├── Loading  (ColorRect)                        dims the screen and blocks the mouse; starts hidden
    │   └── Center → Box → Label "Loading story…", Progress (ProgressBar, indeterminate)
    └── Toast    (PanelContainer, ToastNode)         bottom centre; starts hidden
        └── Message (Label)
```

1. Pressing **Import** opens the file dialog.
2. The chosen file goes to `StoryImport.Import(path)`. It raises `Busy(true)`, which shows the loading overlay and
   disables the menu buttons, and publishes `StoryImportRequestedEvent`. The story service loads the file off
   the main thread (see [the story service](../../story/docs/ink-integration.md#the-story-service-and-imported-stories)),
   so the progress bar keeps moving.
3. On `StoryImportedEvent` it publishes `SceneChangeRequestedEvent` for `CityMap`, which plays the story. It stays
   busy, so nothing else in the menu can be pressed while the city map comes in.
4. On `StoryImportFailedEvent` it raises `Busy(false)` and `ToastShown(reason)`. The toast fades in, stays for its
   **Duration** (4 s) and fades out again; a new message replaces the one showing.

`StoryImport` waits for one import at a time, by its request id. A second file chosen while one is loading is
ignored, and so is an answer that arrives after the menu was freed.

| Node | Script | Signals and methods |
| --- | --- | --- |
| `StoryImport` | `src/menu/nodes/StoryImportNode.cs` | `Import(path)`; raises `Busy(busy)` and `ToastShown(message)`. A bus participant, so the bus wires it. |
| `Toast` | `src/menu/nodes/ToastNode.cs` | `ShowMessage(message)`; raises `MessageChanged(message)`. **Duration** and **Fade**, in seconds. |

Connections inside `story_import.tscn`:

- `Import.pressed` → `FileDialog.popup_file_dialog`
- `FileDialog.file_selected(path)` → `StoryImport.Import`
- `StoryImport.Busy(busy)` → `Import.set_disabled` and `Overlay/Loading.set_visible`
- `StoryImport.ToastShown(message)` → `Overlay/Toast.ShowMessage`
- `Toast.MessageChanged(message)` → `Toast/Message.set_text`

## Hookup

The import is wired into two existing scenes:

1. **`scenes/city_map.tscn`**: the `Story` node has **Plays Imported Story** ticked. Without it, the city map
   keeps playing its default story, `story.ink.json`, even after an import.
2. **`scenes/start_menu.tscn`**: `res://scenes/story_import.tscn` is instanced as the last child of
   `DevTools`, named `StoryImport`.
3. **`scenes/start_menu.tscn`**: `StoryImport.Busy(busy)` is connected to `set_disabled` on each of `Start`,
   `Options`, `Credits`, `Quit` and `Driving`, and to `SetBusy` on `Continue` and `ClearSave`, so the menu buttons are
   inactive while a story loads. A button added to the menu later needs the same connection.
4. **`scenes/start_menu.tscn`**: `Start.ready` is connected to `Start.grab_focus`, so the menu opens with **New game**
   selected and can be played with the keys or a controller (see [controls.md](../../controls/docs/controls.md)).
   With a save game, **Continue** takes the focus over once it hears the save game's status and enables itself
   (`ContinueButtonNode`), so the focus is always on the first enabled button.

The story service needs no hookup. It is the `StoryService` autoload in the project settings. Neither does the save
game's owner, the `SaveGame` autoload (`scenes/save_game.tscn`).

## Build number

The menu shows the build number of the release export in its bottom-right corner, e.g. `Build 20261123.1`. The
pipeline writes the run's build number into the project setting `application/config/version` before it exports
(see [Build number](../../../docs/build-pipeline.md#build-number)). The repository holds no version, so a run from
the editor shows nothing there.

```
StartMenu
├── …
├── BuildNumber        (Label)            anchored bottom right, right-aligned, ignores the mouse
└── BuildNumberSource  (Node, BuildNumberNode)
```

| Node | Script | Signals and methods |
| --- | --- | --- |
| `BuildNumberSource` | `src/menu/nodes/BuildNumberNode.cs` | On `_Ready`, reads `application/config/version`, logs `BuildNumberNode: build '<version>'.` (the [smoke test](../../../docs/build-pipeline.md#smoke-test) checks this line) and raises `BuildNumberChanged(text)`. |

The text comes from `BuildNumber.Label` (`src/menu/models/BuildNumber.cs`): `Build <version>`, or empty when the
project carries no version.

Connection in `scenes/start_menu.tscn`:

- `BuildNumberSource.BuildNumberChanged(text)` → `BuildNumber.set_text`

## Options

The **Options** button (`Menu/Buttons/Options`, after **Start**) opens the options screen, `scenes/options_screen.tscn`,
instanced as the menu's last child, `OptionsScreen`, so it draws over the buttons (see
[options.md](../../options/docs/options.md#the-options-screen)). Connections in `scenes/start_menu.tscn`:

- `Menu/Buttons/Options.pressed` → `OptionsScreen.Open`
- `OptionsScreen.Closed` → `Menu/Buttons/Options.grab_focus`, so the focus comes back to the button
- `DevTools/StoryImport.Busy(busy)` → `Menu/Buttons/Options.set_disabled`, as for
  the other buttons

The pause menu ([pause-menu.md](pause-menu.md)) shows the same options screen during the game, and its Exit to start
menu button comes back here.

The menu's `Music` node cues its theme on the `background` channel of the `Music` autoload, on the `Music` bus ([music.md](../../music/docs/music.md), [audio.md](../../audio/docs/audio.md)).

## Credits

The **Credits** button (`Menu/Buttons/Credits`, after **Options**) is a `SceneChangeButtonNode` whose **Scene** is
`res://scenes/credits/credits.tscn`. The credits open by themselves as that scene comes in, and go back to the start
menu once they are over ([credits.md](../../credits/docs/credits.md#from-the-start-menu)). They refer to the start menu
by path, so the menu can hold them without a dependency loop.

- `DevTools/StoryImport.Busy(busy)` → `Menu/Buttons/Credits.set_disabled`, as for
  the other buttons

## Quit

The **Quit** button (`Menu/Buttons/Quit`, after **Credits**) is a `QuitButtonNode` (`src/menu/nodes/QuitButtonNode.cs`).
Pressed, it runs the .NET finalizers that are due and then quits the scene tree; a C# wrapper finalized while Godot shuts
down would crash the game on the way out.

- `DevTools/StoryImport.Busy(busy)` → `Menu/Buttons/Quit.set_disabled`, as for
  the other buttons

## Dev tools

The dev tools show in debug builds only: the editor's runs and debug exports, never a release export. They all sit in
one container, `DevTools`, which hides itself in a release export:

```
DevTools         (VBoxContainer, DevToolsNode)
├── Label        "Dev tools"
├── Driving      (Button, DriveButtonNode)       "Driving test"
├── ClearSave    (Button, ClearSaveButtonNode)   "Clear save"
└── StoryImport  (scenes/story_import.tscn)
```

| Node | Script | Signals and methods |
| --- | --- | --- |
| `DevTools` | `src/menu/nodes/DevToolsNode.cs` | On `_Ready`, sets its own `Visible` to `OS.IsDebugBuild()`. |

Nothing is connected for this, so the container can be moved anywhere in the menu, and a dev tool added later only
needs to go inside it. The import's toast, which **Continue**, **New game** and **Clear save** use too, sits in the
import's `Overlay` `CanvasLayer`, which does not follow the hidden container, so it still shows in a release export.
