# Game options

The options the player chooses for the whole game, such as how fast the story's text appears and how loud the music
plays. They start from the designer's defaults and are kept in the player's options file. The options screen changes
the volumes (see [The options screen](#the-options-screen)).

## The options

| Category | Option | Default | |
| --- | --- | --- | --- |
| Text | `RevealSpeed` | 90 px/s | How fast a paragraph is revealed as the player reads: the speed of the sweep down it. |
| Text | `FastForwardSpeed` | 720 px/s | How fast a paragraph is revealed while the player holds the advance ([dialog-view.md](../../dialog/docs/dialog-view.md#hurrying-and-fast-forward)). The pauses between paragraphs and the choices' fades shorten in step: they are multiplied by `RevealSpeed / FastForwardSpeed`. |

| Audio | `MusicVolume` | 0.7 | How loud the music plays, on the `Music` bus. |
| Audio | `VoiceVolume` | 1 | How loud the characters' voices play, on the `Voice` bus. |
| Audio | `EngineVolume` | 1 | How loud the bike's engine plays, on the `EngineTone` bus. |

Each volume is a linear gain from 0 (silent, the bus is muted) to 1 (as mixed), set on its audio bus by the
`AudioVolumes` autoload ([audio.md](../../audio/docs/audio.md)). A volume out of bounds is clamped, and one that is
not a number is replaced by its default (`AudioOptions.Clamped`).

Music starts at 70%, and its slider still covers 0–100%. Saved player volumes override these defaults.

Both speeds are between 10 and 5000 px/s, and fast-forward is never slower than reading (`TextOptions.Clamped`).
The debug skip ([dialog-view.md](../../dialog/docs/dialog-view.md#debug-skip)) is always instant.

The defaults are `content/options/game_options.tres`, a `GameOptionsResource` (`authoring/`). Change them in the
Inspector.

## How it works

| Part | Where |
| --- | --- |
| The options | `GameOptions`, with one record per category: `TextOptions`, `AudioOptions` (`models/`, pure, tested) |
| The defaults, and the player's choices | `GameOptionsResource` (`authoring/`), `content/options/game_options.tres` |
| The owner | `GameOptionsNode` (`nodes/`), the `GameOptions` autoload: `scenes/game_options.tscn` |
| The events | `GameOptionsRequestedEvent`, `GameOptionsChangedEvent`, `GameOptionsChangeRequestedEvent`, `GameOptionsChangeRejectedEvent` (`events/`) |

- **One owner.** The `GameOptions` autoload outlives every scene, and the bus finds it like any other participant. On
  ready it starts from its `Defaults` and reads over them whatever the player's options file holds
  (`user://options.cfg`). It then keeps only the `GameOptions` built from them; the resource is not held.
- **Reading them.** The owner publishes `GameOptionsChangedEvent(Options)` once the bus is set up, and in answer to every
  `GameOptionsRequestedEvent`. A node in a newly loaded scene asks for them on its own bus setup, as the dialog's
  `DialogOptionsNode` does.
- **Changing them** (the options screen's job). Publish `GameOptionsChangeRequestedEvent(RequestId, Options)`. The owner
  brings the options within their bounds and saves them. It then answers with exactly one
  `GameOptionsChangedEvent(Options, RequestId)`, which every listener takes up at once, or with one
  `GameOptionsChangeRejectedEvent(RequestId, Reason)` if the file could not be written. In that case the options
  stay as they were. Match the answer by its `RequestId`.
- **The options file** is a `ConfigFile` with one section per category of the resource (`[text]`, `[audio]`) and one key per
  option, by its property name. `GameOptionsResource.SaveTo` and `LoadFrom` go through every exported option, so a
  new option is saved without more code. A file written before an option existed still loads, and that option
  keeps its default. A value of the wrong type is warned about and ignored. The file holds values only, never a
  resource or a script, so a file edited by hand cannot run code.

## The options screen

`scenes/options_screen.tscn` holds three sliders, one per volume, and a Back button. The start menu and the pause menu
([pause-menu.md](../../menu/docs/pause-menu.md)) each instance it; it knows neither of them, and refers to no other
scene, so it can be shown from anywhere without a dependency loop.

```
OptionsScreen    (Control, full rect, OptionsScreenNode)   starts hidden
├── Dim          (ColorRect)                               dims what is behind and blocks the mouse
└── Center → Panel → Margin → Rows
    ├── Title                     "Options"
    ├── MusicLabel, MusicSlider   (HSlider 0..1, step 0.05)
    ├── VoiceLabel, VoiceSlider
    ├── EngineLabel, EngineSlider
    └── Back     (Button)
```

- **Showing the options.** `OptionsScreenNode` is a bus participant. On its bus setup it publishes
  `GameOptionsRequestedEvent`, and it raises `MusicVolumeChanged`, `VoiceVolumeChanged` and `EngineVolumeChanged` with
  the volumes it is to show. They are connected to the sliders' `set_value_no_signal`, so showing a value never asks
  for it again.
- **Changing them.** A slider's `value_changed` goes to `OnMusicVolumeChanged` (and so on), which publishes a
  `GameOptionsChangeRequestedEvent` for the known options with that volume, so the player hears it at once. Each step of
  a slider is a request; `OptionsEditor` (`models/`, pure, tested) keeps track of them. Only the latest request counts:
  an answer to an older one, or a change made elsewhere, never moves a slider back while a newer request waits. A
  rejected latest request shows the owner's options again.
- **Opening and closing.** `Open()` shows the screen and raises `Opened`, connected to `MusicSlider.grab_focus`.
  `Close()` hides it and raises `Closed`; the host connects that to give the focus back to its button. Back and
  `ui_cancel` (Esc, controller B) close it.
- **Without a mouse.** Up and Down move between the sliders and Back, and Left and Right move the focused slider a step
  ([controls.md](../../controls/docs/controls.md#menus-and-dialogs)). The screen traps the focus: every slider and Back
  has an explicit neighbour on all four sides and a next and previous, chained Music ↔ Voice ↔ Engine ↔ Back, with
  the ends and the sides pointing at the control itself. Without them Godot looks for the nearest control on screen,
  and the start menu's buttons sit right behind the panel. A row added to the screen must be linked into that chain.

Connections inside `options_screen.tscn`:

| Signal | Target method |
| --- | --- |
| `MusicSlider.value_changed`, `VoiceSlider.value_changed`, `EngineSlider.value_changed` | `OptionsScreen.OnMusicVolumeChanged`, `OnVoiceVolumeChanged`, `OnEngineVolumeChanged` |
| `OptionsScreen.MusicVolumeChanged`, `VoiceVolumeChanged`, `EngineVolumeChanged` | the matching slider's `set_value_no_signal` |
| `Back.pressed` | `OptionsScreen.Close` |
| `OptionsScreen.Opened` | `MusicSlider.grab_focus` |

To show it from another menu: instance it as the menu's last child (so it draws on top), connect the menu's button
`pressed` → `OptionsScreen.Open`, and `OptionsScreen.Closed` → that button's `grab_focus`.

## Adding an option

1. Add the field to the category's record in `models/` (or a new record for a new category, a property of
   `GameOptions` with its default, as `Audio` is), with its default and its bounds in `Clamped()`. Test it.
2. Add the `[Export]` to `GameOptionsResource`, under its `[ExportCategory]`, with a field-backed setter that
   calls `EmitChanged`, and set it in `ToGameOptions` and `FromGameOptions`.
3. Set its default in `content/options/game_options.tres`.
4. Read it from `GameOptionsChangedEvent` where it is used.

## Verification

`tests/godot/options-verification.tscn` checks the autoload, the owner's answers, a change saved and read back by a
new owner, a change that cannot be saved, the options file's categories and types, a file written before the volumes
existed, and the audio buses' volumes:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/options-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `OPTIONS VERIFICATION PASSED`.

`tests/godot/menu-verification.tscn` checks the options screen with a real owner and `AudioVolumesNode`, wired by a bus
of its own and saving to a file of its own: the volumes shown, the focus, a slider moved and saved, a change from
elsewhere, Left/Right steps, Up/Down staying inside, and closing ([tests/godot/README.md](../../../tests/godot/README.md#menu-verification)).
