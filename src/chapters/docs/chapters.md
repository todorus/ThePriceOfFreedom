# Chapters

A story opens each chapter on a **chapter screen**. The canonical campaign advances through four chapters without
power tracking or a power-shift screen. Its chapter-screen instance has an empty Characters list.

The reusable **power shift screen** remains experimental support for other stories and its verification fixture.
It shows how the power of the city's elite moved during a chapter. The examples below describe that optional feature.

## For writers

```ink
CHAPTER 1: The Cover-Up
…
~ heiress_power += 10
~ treasurer_power -= 5
POWERSHIFT
+ [CONVERSATION: garage Go home]
```

| Line | Shows |
| --- | --- |
| `CHAPTER <NUMBER>: <TITLE>` | A black screen: `CHAPTER <NUMBER>` fades in, then the title under it. The game records each character's power at the chapter's start. |
| `POWERSHIFT` | A black screen headed *Power is shifting*: each character's image above a bar from 0 to 100, filling from their power at the chapter's start to their power now. |

- **A line of its own.** The line is trimmed, so whitespace around it is fine, but nothing else may be on it. `CHAPTER`
  and `POWERSHIFT` are in capitals. The number is a whole number, the space after the colon is optional, and the title
  is required.
- **A screen, not dialogue.** The line is not shown in the dialog: the dialog panel is hidden while the screen is on,
  and everyone leaves the stage as it comes on. The screen ends the dialogue: a line after it brings the panel back
  empty, as a new dialogue with nobody on stage, so nothing of what came before the screen, such as the last chapter's
  closing lines, is shown. Conversations and missions after it, such as the map's options after a power shift, go
  straight to the map. The story waits until the screen's animation is over, then
  goes on; choices that follow the line, such as the map's options after a power shift, are offered only
  then.
- **A mistake is shown as written.** A line that starts with `CHAPTER` and a space, or with `POWERSHIFT`, but does not
  follow the format (`CHAPTER one: …`, `CHAPTER 1:` with no title, `POWERSHIFT now`) is logged as an error and shown in
  the dialog as narration, so it is easy to spot.
- In Inky both are plain lines of text.

### Power

Power is kept in the story's own variables, named after each character's id, and declared in the story's
`variables.ink`, below the marker line:

| Variable | Holds | Set by |
| --- | --- | --- |
| `<id>_power` | The character's power now, such as `heiress_power`. | The story: `~ heiress_power += 10` |
| `<id>_power_at_chapter_start` | Their power when the chapter opened. | The game, as each `CHAPTER` line plays: it copies `<id>_power` into it. |

A full bar is 100. Power outside 0 to 100 is shown at the nearest end. A variable the story does not declare reads
as 0 on the power shift, and is not recorded at a chapter's start; both log a warning naming the `VAR` line to add.
Which characters have power is set on the screens (see [Scenes](#scenes)).

The isolated chapter verification story starts everyone at 33, then gives the heiress +10 and the others −5.
These variables and changes are absent from the canonical campaign.

## How it works

```
StoryNode ── StoryLineEvent("CHAPTER 1: The Cover-Up") ──► DialogNode (Presenter)
  StoryScreens.Read(text) is a screen: the dialog shows nothing, and holds what the story shows next
  ── StoryScreenShownEvent(story, turn, ChapterHeading | PowerShift) ──► ChapterScreenNode | PowerShiftScreenNode
     ⇄ StoryVariablesReadRequestedEvent / StoryVariablesReadEvent            (both: the power)
     ⇄ StoryVariablesWriteRequestedEvent / StoryVariablesWrittenEvent | …WriteRejectedEvent (chapter: the record)
     the screen's AnimationPlayer plays; animation_finished
  ◄── StoryScreenFinishedEvent(story, turn) ── once the animation is over and every request is answered
DialogNode: StoryContinueRequestedEvent(turn) if the line can continue; then shows what it held (choices, the end)
```

- `StoryScreens` (`models/`) reads a line as a `ChapterHeading`, a `PowerShift`, a `MalformedScreen` or nothing.
- `DialogSession.OnScreen` / `OnScreenFinished` (`dialog/models/`) keep the turn of the screen on show. While one is,
  the presenter queues every story event it gets, and shows them, in order, once the screen has finished. A finished
  event for another turn changes nothing. `OnScreen` also empties the cast, so the stage is cleared behind the screen, and puts a dialog in use aside
  (`DialogMode.Screen`) so the panel is hidden while the screen is on. What the story shows after it starts a new
  dialogue (`DialogSession.StartsDialogue`): the presenter raises `DialogueStarted`, which clears the dialog's column.
- `ScreenProgress` (`models/`) is what a screen node waits for: its animation, and the answer to the one request it
  has out, in either order. An answer to another request, or a late one, changes nothing.
- `CharacterPowers` and `ChapterRecord` (`models/`) turn the story's variables into the bars and into the record.
- The story node (`story/nodes/StoryNode.cs`) answers the variable requests for any feature: a read with every value
  (`null` for one the story does not declare), a write with all values set or none, and only while it waits for the
  player. Telemetry records every request and answer.

The flow does not depend on connection order: every request carries an id, every screen its story and turn, and the
story goes on only on the screen's answer, so it works the same with deferred connections.

A scene that plays a story with chapters needs both screens: a story stops at a `CHAPTER` or `POWERSHIFT` line until a
screen answers it.

## Scenes

| Scene | Root | |
| --- | --- | --- |
| `scenes/chapters/chapter_screen.tscn` | `ChapterScreenNode` | `Background` (black `ColorRect`), `Center/Lines/Chapter` and `Center/Lines/Title` (white `Label`s), `AnimationPlayer` with `open`. |
| `scenes/chapters/power_shift_screen.tscn` | `PowerShiftScreenNode` | `Background`, `Center/Content/Header` (*Power is shifting*), `Center/Content/Characters` (an `HBoxContainer` with `CharacterPowersNode`, **Entry** = `character_power.tscn`), `AnimationPlayer` with `shift`. |
| `scenes/chapters/character_power.tscn` | `CharacterPowerEntryNode` | `Image` (`TextureRect`), `Bar` (`ProgressBar`, 0 to 100), `AnimationPlayer` with `fill`. |

Both screens export **Characters**: the `CharacterResource`s whose power they deal with, in the order shown (the
heiress, the treasurer and the shepard). The power shift shows each character's head sprite
(`Representation.Head`). Both start hidden, show themselves with their screen, and hide once it is done.

Each scene is wired inside itself, so a designer can change the look and the timing without code:

| Scene | Connection |
| --- | --- |
| chapter screen | `ChapterChanged(chapter)` → `Center/Lines/Chapter.set_text` |
| | `TitleChanged(title)` → `Center/Lines/Title.set_text` |
| | `Opened()` → `AnimationPlayer.play`, extra argument `"open"` |
| | `AnimationPlayer.animation_finished` → `OnAnimationFinished` |
| power shift screen | `PowerShifted(powers)` → `Center/Content/Characters.ShowPowers` |
| | `Opened()` → `AnimationPlayer.play`, extra argument `"shift"` |
| | `AnimationPlayer.animation_finished` → `OnAnimationFinished` |
| character power | `ImageChanged(image)` → `Image.set_texture` |
| | `ValueChanged(value)` → `Bar.set_value` |
| | `Shown()` → `AnimationPlayer.play`, extra argument `"fill"` |

### Timing

The animations are the timing; the screen answers when its animation ends.

| Animation | Default |
| --- | --- |
| `open` (chapter) | `Chapter` fades in over 0–0.8 s, `Title` over 1.3–2.1 s, both hold, then the whole screen fades out over 3.8–4.4 s. |
| `shift` (power shift) | The header and the characters fade in over 0–0.6 s, hold, then the whole screen fades out over 4.4–5.0 s. |
| `fill` (each character) | Animates the entry's **Progress** from 0 to 1 over 0.8–2.4 s, easing in and out. The bar shows the power at the chapter's start at 0 and the power now at 1. |

Keep `shift` longer than `fill`, so the bars have filled before the screen goes.

### On the city map

`scenes/city_map.tscn` has a `CanvasLayer` named `Screens` (**Layer** 2, above `UI`) with both screens instanced
under it. They are bus participants, so they need no connections. For another scene that plays a story with
chapters:

1. Under the scene root, add a `CanvasLayer` named `Screens`, with a **Layer** above the dialog's.
2. Instance `res://scenes/chapters/chapter_screen.tscn` and `res://scenes/chapters/power_shift_screen.tscn` under it.

## Verification

`tests/godot/chapter-verification.tscn` plays `tests/godot/chapter_story.ink.json` on the city map, through the main
scene, once with the scenes' connections as they are and once deferred (see
[tests/godot/README.md](../../../tests/godot/README.md#chapter-verification)).
