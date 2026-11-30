# Dialog view

The dialog view shows an ink story as a single vertical scroll of text. Each line fades in from top to bottom under
the previous one, so the text slowly grows, until the story offers a choice. The choices then appear under the text
as a column of buttons, inside the same scroll area, and the view glides down so it always ends on the newest text,
and on the buttons when they are shown. Pressing a button removes the buttons and the story reads on.

The first choice has the focus as the choices appear, so they can also be picked without a mouse: W/S, the arrow
keys, the left stick or the D-pad move up and down through them, and Enter, Space or the controller's A picks one
(see [controls.md](../../controls/docs/controls.md)).

The player sets the pace: a tap of Accept or a click shows the line whole at once, and holding it fast-forwards (see
[Hurrying and fast-forward](#hurrying-and-fast-forward)). How fast text appears is a game option.

## Trying it

Open the project, press F5 and click **City map** in the start menu. `scenes/city_map.tscn` plays
`content/stories/story/story.ink` in a dialog panel over the map. It needs the main scene's event bus and world, so it
only works opened through the main scene.

## How it works

```
Map             (Node3D)
├── CityMap …                            the map, see city-map-game.md
├── Story       (StoryNode)              StoryPath = res://content/stories/story/story.json
├── ItemStory, CharacterStory, LocationStory, TimeStory, ClockStory, StageStory
├── Presenter   (DialogNode)             the bus adapter
├── Bark        (DialogBarkNode)         an AudioStreamPlayer; CharacterRegistry = character_registry.tres
├── Advance     (DialogAdvanceNode)      the player's tap and hold
├── DebugSkip   (DialogSkipNode)         Tab skips to the map, in debug builds
├── TextOptions (DialogOptionsNode)      the game's text speeds, for the column
├── LocationMusic (LocationMusicNode)    the #bgm_ tracks, see location-music.md
└── UI          (CanvasLayer)
    ├── Cast        (DialogCastNode)     the left 60% of the screen, under the panel's left edge; starts hidden
    └── DialogPanel (PanelContainer)     the right 40% of the screen; theme dialog_theme.tres; starts hidden
        └── Scroll  (DialogScrollNode)   follows the bottom
            └── Margin (MarginContainer)
                └── Column (DialogColumnNode)  RevealShader = res://src/dialog/nodes/reveal.gdshader
```

| Node | Script | Does |
| --- | --- | --- |
| `Presenter` | `DialogNode` | Consumes the story's line, choice, end and failure events, and raises them as `LineShown(turn, line)` (a `DialogLineDto`; see [Speakers](#speakers)), `CastChanged(members, speaker)`, `ChoicesShown(turn, texts)`, `HandOffShown(turn)` (map options), `BarkRequested(turn, bark)` (a `DialogBarkDto`; see [Barks](#barks)), `Ended()` and `Failed(reason)`, `ActiveChanged(active)` when the dialog comes into or out of use (out of use while the player picks on the map or a [screen](#screens) is on), and `DialogueStarted()` as a new dialogue comes into use: the first time, after the map and after a [screen](#screens). Publishes `StoryContinueRequestedEvent` when told a line is revealed (`OnLineRevealed(turn)`), `StoryChoiceSelectedEvent` when told a choice was pressed (`OnChoicePicked(turn, position)`), and the map option events (see [Map options](#map-options)). A bus participant, so the bus wires it. |
| `Column` | `DialogColumnNode` | Adds each line as a paragraph and reveals it, one after another; adds the choices as buttons once every line before them is revealed, and The End once the story ends (see [The end](#the-end)). `Clear()` empties it. Raises `LineRevealed(turn)`, `ChoicePicked(turn, position)`, `HandedOff(turn)`, `ContentGrew(duration)` and `EndPressed()`. |
| `Bark` | `DialogBarkNode` | An `AudioStreamPlayer`. Plays the variation a bark names, or a random one, of the bark the speaker registers (`OnBarkRequested`), cutting off the one playing, and stops on `OnDialogueStarted()`. **Seed** seeds the random pick (0, the default, seeds it afresh each run). |
| `Advance` | `DialogAdvanceNode` | Reads `ui_accept` and the left mouse button while the dialog is in use (`SetActive(active)`), and a click on the panel (`OnGuiInput(event)`). Raises `Hurried()` on a press, and `FastForwardChanged(held)` once it is held for `HoldDelay` and when it is let go. See [Hurrying and fast-forward](#hurrying-and-fast-forward). |
| `DebugSkip` | `DialogSkipNode` | In a debug build, raises `SkipRequested()` on `debug_skip` while the dialog is in use (`SetActive(active)`), and publishes `DialogSkipRequestedEvent`. See [Debug skip](#debug-skip). |
| `TextOptions` | `DialogOptionsNode` | Asks for the game options on setup, and raises `TextSpeedChanged(reveal, fastForward)` with every `GameOptionsChangedEvent` ([options.md](../../options/docs/options.md)). A bus participant, so the bus wires it. |
| `Scroll` | `DialogScrollNode` | When the content grows, glides to the bottom in the time the new content takes to appear (at least `MinimumGlide`). |

The column reveals a paragraph by sweeping a soft edge down it at the reading speed, a game option. Every frame it reads the
paragraph's height as laid out at that moment, and stops once the edge has passed it. The reveal therefore never
depends on when the column lays a paragraph out ([reveal-cut-off.md](reveal-cut-off.md)). A revealed paragraph
drops the effect, so it stays whole when it wraps anew. The scroll's glide likewise heads for the current bottom
every frame.

The story only reads on once the player has seen the line: `DialogNode` asks for the next line when the column says
the line is revealed. The column hands each turn back as an id; `DialogSession` (`models/`) decides whether the
story still waits for that turn, so a repeated or late answer is dropped however the signals are connected. The
dialog shows the first story it hears from in its scene.

What the story reads waits, in order, until the presenter has the world: the bus delivers an event published while
another is being delivered straight away, so a story's first line can reach the presenter before the world it was
read from. The presenter asks for the world on setup, and shows what waited once the answer arrives.

Choices pressed are not echoed by the view: ink shows a choice's text itself, as the next line, unless the writer
put it in brackets (`* [Think]`).

### Tuning

On `Column`:

| Setting | Default | |
| --- | --- | --- |
| `RevealSoftness` | 48 | The height of the reveal's soft edge, in pixels. |
| `PauseAfterLine` | 0.35 | The pause after each paragraph, in seconds. |
| `ChoiceFade`, `ChoiceStagger` | 0.4, 0.12 | How long each choice button fades in, and how long after the one above it it starts. |

How fast the reveal sweeps down a paragraph is not set on the column. It is the player's reading speed, a game option
(`RevealSpeed`, 90 px/s by default; see [options.md](../../options/docs/options.md)), which the column takes with
`SetTextSpeed`. On `Advance`, `HoldDelay` (0.3 s) is how long the advance is held before it fast-forwards.
| `RevealShader` | `reveal.gdshader` | The top-to-bottom reveal. Without it, paragraphs fade in as a whole. |

The look comes from `content/ui/dialog_theme.tres`: the story's lines use the `DialogLine` variation (see
[Text styles](#text-styles)), the choices `Button`, The End the `DialogEnd` variation of `Button` and a failure's
reason the `DialogFailure` variation. The column's width is its minimum width in the scene.

## The end

When the story ends, the column closes it with **The End**, a button centred under the last line, once that line is
revealed. It fades in like the choices (`ChoiceFade`) and takes the focus the same way, so it can be pressed with the
keys or a controller, and a held fast-forward cannot press it. A debug skip stops at it. Pressing it raises
`EndPressed()` once, and the button is disabled. On the city map, `EndPressed` opens the credits
([credits.md](../../credits/docs/credits.md)). The button uses the theme's `DialogEnd` variation of `Button`, which has
the choices' look unless the theme sets it apart.

## Hurrying and fast-forward

The player sets the pace with the advance: Accept (Enter, Space, the controller's A) or the left mouse button.
`DialogAdvanceNode` reads it, and `AdvancePress` (`models/`) tells a tap from a hold.

- **A tap** (`Hurried` → `Column.Hurry`) finishes what is being shown: the paragraph being revealed is shown whole at
  once. A tap in the pause after it ends the pause, so the story reads on, and a tap while the choices fade in
  shows them at once. It never picks a choice.
- **A hold** of `HoldDelay` (`FastForwardChanged(true)` → `Column.SetFastForward`) fast-forwards until it is let
  go. Paragraphs are revealed at the fast-forward speed, a game option (720 px/s by default). The pauses after them
  and the choices' fade are shortened in step, by the reading speed as a share of the fast-forward speed.
- **Choices are safe from the press.** A focused choice button takes Accept first, so a press on it picks it as
  before. Choices that appear during a hold do not take the focus until the hold is let go, so the held key cannot
  press one. The next press then picks the first.
- The advance only works while the dialog is in use: `Presenter.ActiveChanged` turns it off while the player picks on
  the map, and that ends a hold. A press is one press whatever gives it, and it ends once nothing that gives it is
  held any more.

The column's pace is a `RevealPace` (`models/`): the text options, whether the advance is held, and whether a
[debug skip](#debug-skip) runs. Whatever the pace, every line is still answered with `LineRevealed` and every pick
with `ChoicePicked`, in order, so the story reads exactly as it would at the reading speed.

## Debug skip

For testing, in debug builds only (the editor's runs and debug exports), `debug_skip` (Tab, the controller's Back)
runs the dialog on to the next options on the map, or to the story's end:

- Every line is shown whole at once, with no pauses, and the first of every ordinary choice is picked as it is shown,
  without showing its buttons.
- It stops when the story hands off to the map (a conversation or a mission to pick) or ends or fails. The player
  then picks on the map as usual. A chapter or power shift screen on the way plays as usual, and the skip goes on
  after it.
- The story reads exactly as it would at the player's pace: every line is answered and every pick is made through the
  same turns, so each read is committed to the world as usual. Telemetry shows a `DialogSkipRequestedEvent` where the
  skip began.

`DialogSkipNode` reads the action before the GUI does, and marks it handled while the dialog is in use, so Tab does
not also move the focus. In a release build it does nothing. The column (`SkipToMap`) raises `SkipEnded()` when the
skip is over. A drive has its own skip ([driving.md](../../driving/docs/driving.md#debug-skip)).

## Speakers

A paragraph that starts with a character's id and a colon is spoken by that character (see
[ink-integration.md](../../story/docs/ink-integration.md#speakers) for writers):

```ink
CLAIRE: Claire looks pensive, but then suddenly speaks up "I hope I can trust you with this" and locks her gaze upon you.
```

`DialogLines` (`models/`) reads each line for the presenter:

- The prefix is matched against the ids of the world's characters, whatever its capitalisation (an exact match wins
  over one that only differs in case). It is syntax: the column shows the text after it.
- A prefix that names no character, or several that differ only in case, is not syntax. The line is narration,
  shown as written, and the presenter logs a warning, so a typo such as `CLAIRR:` shows up.
- Text in quotes is speech, the rest narration, in every line, with or without a speaker. Speech opens with `"`
  (closed by the next `"`) or `“` (closed by `”`), includes its quote marks, and runs to the end of the paragraph
  if it is not closed.

### Barks

A line tagged `#bark: <id>` or `#bark: <id>-<variation>` (see
[ink-integration.md](../../story/docs/ink-integration.md#barks) for writers) makes its speaker bark. `Barks`
(`models/`) reads the tag with `StoryTags` (`story/models/`), which reads any `key: value` tag, into a `BarkReading`:
the speaker, the bark id as written and the variation, counting from 1, or none. The presenter raises
`BarkRequested(turn, bark)` right after `LineShown` for the same turn, with the reading in a `DialogBarkDto`, as a
signal cannot carry a missing number. A bark tag it cannot use (on narration, without an id, or a second one on a
line) is logged as a warning.

`Bark` (`DialogBarkNode`) looks the bark up in its `CharacterRegistry`: the character's `Barks`, by id in any
capitalisation (see [barks.md](../../characters/docs/barks.md)). The bark's `AudioBarkResource.Clip` gives the clip:
`BarkVariations.Pick` (`models/`) turns the variation into an index into its clips, clamping it to the first or last,
or picks one with the node's random number generator when the tag names none. A missing character or bark, or a
bark without clips, plays nothing and warns once. Each request carries what to play, so it works the same whether its connections are deferred or not;
`tests/godot/bark-verification.tscn` checks both.

### Text styles

The column shows lines as `RichTextLabel`s with the theme's `DialogLine` variation. Its two styles are tuned in
`content/ui/dialog_theme.tres`:

| Style | Theme items of `DialogLine` | Default |
| --- | --- | --- |
| Narration | `default_color`, `normal_font`, `normal_font_size` | regular, `Color(0.8, 0.82, 0.81)`: slightly off-white |
| Speech | `speech_color` (a custom color item), `bold_font`, `bold_font_size` | bold, `Color(1, 1, 1)` |

Without a `speech_color` the speech is white. Story text is added as plain text, so brackets in it are never read as
BBCode.

### The cast

`DialogSession.Cast` (`DialogCast`, `models/`) is who takes part in the dialogue: each character joins the first
time they speak, since ink cannot look ahead to who will. A dialogue starts with nobody: the cast empties when the
dialog hands over to the map, so everyone has left the stage before the journey, and no one from the last dialogue is
still there when the player arrives. A [screen](#screens) ends the dialogue the same way, and clears the stage as it
comes on.

The story also brings characters on stage with `enter_stage(character)`, and takes them off with
`exit_stage(character)` and `clear_stage()` (see
[Entering and leaving the stage](../../story/docs/ink-integration.md#entering-and-leaving-the-stage)).
`StageStoryIntegration` (`models/`, bound by `StageStoryNode`) gives them as the directions `EnterStage`, `ExitStage`
and `ClearStage`, which the story publishes in a `StoryDirectionsEvent` just before the line, choices or end they
come with. The session keeps them (`DialogSession.Directions`) until that line, choices or end, and applies them to
the cast (`DialogCast.Direct`) after a new dialogue has started and before the line's speaker joins. So the view hears
of one cast per line, a character who leaves and speaks again in the same line never flickers, and one who enters
before the first line after the map stays. Speaking again brings a character back, at their place in the row. The presenter raises
`CastChanged(members, speaker)` whenever the cast changes: every member's id, in the order they stand, and
the speaker of the line on show, or `""` for narration. It always carries the whole cast, so the last one received
is the one to show, however the signal is connected.

#### Stage order

Where a member stands is decided by their character's **Order** (`Character.Order`, authored on the
`CharacterResource`; see [portraits.md](../../characters/docs/portraits.md#stage-order)): lower stands further
left, higher further right. Members with the same order stand in the order they joined, so with every order at its
default of 0 the row is the order they first spoke. `DialogCast.Members` keeps the order they joined;
`DialogCast.Arranged(world)` gives the row, and the presenter raises that. A newcomer is thus inserted at their place in
the order, not at the end: a character with a negative order always stands left of those at 0, one with a positive
order right of them. A member the world does not hold stands at order 0.

`DialogCastNode` (`nodes/`, a `Container`) shows it: one `Entry` scene per member, handed their full sprite
(`CharacterRepresentationResource.Full`, from the registry; see [portraits.md](../../characters/docs/portraits.md)).
Each member stands in a slot of the node's full height, as wide as the width allows when it is split between them,
but never wider than `ListenerWidthShare` of it: with the default of 0.3, up to three members get 30% each, four a
quarter. The slots spread from the node's left edge to its right edge with equal space between them. A lone visible
member stands at the right edge when their authored `Order` is positive, leaving the left empty; zero and negative
orders stand at the left edge (`CastRow.Slots`, `models/`). The node snapshots each new member's order from the
registry through `ToCharacter()`, defaulting to 0 if unavailable. Members still fading out count until removed, and
casts of two or more keep the same layout regardless of order values. When the cast changes, those who stay move
and resize to their new slot over `ResizeDuration`; a newcomer appears in theirs at once, at a listener's size, and
everyone is put in their place at once when the node itself changes size.

The speaker grows out of their slot without moving anyone: their slot is widened by `SpeakerWidthShare` over
`ListenerWidthShare` (with the defaults, from 30% to 40%, or from a quarter to a third among four), centred on it and
kept inside the node's edges, so one at the left edge grows to the right and one at the right edge grows to the left
(`CastRow.Speaking`). They are drawn in front of the others (`ZIndex` 1), so they overlap their neighbours a little.
A member grows when they start speaking and
shrinks when they stop over `SpeakerScaleDuration`; a newcomer who speaks, as most do, grows out of their slot
that way while fading in, so keep the entry's `EnterFade` shorter than this for the growth to show. The height stays the node's, so a sprite that already fills the
height grows no further. During narration nobody grows. A member who leaves keeps their slot until they are gone, and the others then spread out; one who comes
back before then comes back where they stand. A character without a full sprite is left out, with one warning, and
without an `Entry` scene nobody is shown. It ignores the mouse, so the map under it stays usable.

| Setting | Default | |
| --- | --- | --- |
| `CharacterRegistry` | | Where the sprites are found: `res://content/characters/character_registry.tres`. |
| `Entry` | | The scene shown for each member; its root implements `IDialogCastEntry`. The city map uses `res://scenes/dialog/cast_member.tscn`. |
| `ListenerWidthShare` | 0.3 | The widest a member's slot may be, as a share of the node's width. |
| `SpeakerWidthShare` | 0.4 | The widest the speaker may be, as a share of the node's width; they grow out of their slot by this over `ListenerWidthShare`. |
| `ResizeDuration` | 0.6 | How long a member takes to move and resize to a new slot, in seconds. |
| `SpeakerScaleDuration` | 0.3 | How long a member takes to grow when they start speaking, or shrink when they stop, in seconds. |

#### The cast entry

The entry scene decides how a member looks in their slot. Its root implements `IDialogCastEntry` (`nodes/`):
`ShowCharacter(full)` hands it the sprite, `Enter(speaking)` brings the member on, `ShowSpeaking(speaking)` tells it
whether they speak (or the line is narration) or listen, and `Leave(left)` takes them off, calling `left` once they
are gone, unless `Enter` brought them back first.

`scenes/dialog/cast_member.tscn` is the one the city map uses:

```
CastMember (Control, DialogCastEntryNode)  fills the slot the cast gives it
└── Fit    (AspectRatioContainer)          full rect; Stretch Mode Fit; Alignment: horizontal Center, vertical End
    └── Sprite (TextureRect)               Expand Mode Ignore Size; Stretch Mode Scale
```

`DialogCastEntryNode` raises `SpriteChanged(sprite)` → `Sprite.set_texture` and `AspectChanged(ratio)` (the sprite's
width over its height) → `Fit.set_ratio`, so the sprite is as large as fits in the slot, with its feet on the bottom
edge, centred. To have a member fill the slot's width or height instead, change **Stretch Mode** on `Fit`; to stand
them elsewhere in the slot, change its **Alignment**. The node fades itself in and out and tints itself while another
speaks; the speaker is in full colour, and during narration everyone is:

| Setting | Default | |
| --- | --- | --- |
| `ListenerTint` | `(0.65, 0.65, 0.65)` | The modulate of those who listen while another speaks. |
| `TintFade` | 0.25 | How long a member takes to change to or from the tint, in seconds. |
| `EnterFade` | 0.5 | How long a new member takes to fade in, in seconds. |
| `ExitFade` | 0.5 | How long a member who leaves takes to fade out, in seconds. |

## Screens

A line written `CHAPTER <NUMBER>: <TITLE>` or `POWERSHIFT` is not shown in the dialog: it is a screen of its own
([chapters.md](../../chapters/docs/chapters.md)). The presenter reads every line with `StoryScreens`
(`chapters/models/`) before it reads its speaker. For a screen it raises no `LineShown`; it publishes
`StoryScreenShownEvent(story, turn, screen)`, and `DialogSession.OnScreen` keeps the turn. Until the screen's node
answers with `StoryScreenFinishedEvent` for that story and turn, everything else the story shows waits in the
presenter's queue, such as the choices after a power shift. On the answer, the presenter asks the story to go on if
the line can continue, then shows what waited, in order.

The dialog steps aside behind a screen. If it was in use, `DialogSession.OnScreen` sets `DialogMode.Screen` and the
presenter raises `ActiveChanged(false)`, so the panel and the cast are hidden before the screen comes on and never show
through as it fades out. Everyone leaves the stage too: the presenter raises `CastChanged` with nobody. What the story
shows after the screen decides what comes back:

- A line, choices or the end bring the dialog back as a new dialogue: the screen ended the one before. The presenter
  raises `DialogueStarted()`, which clears the column, then `ActiveChanged(true)`, and publishes
  `MapOptionsWithdrawnEvent`, as after the map (`DialogSession.StartsDialogue`). The panel shows nothing of what came
  before the screen, such as the last chapter's closing lines. A debug skip runs on: clearing the column does not stop
  it.
- Map options go straight to the map. The dialog stays hidden until the hand-off.

The directions still to apply wait for the next line, which applies them to the empty stage. A screen while the map is
in use, or before anything was shown, leaves the view in use as it is. A line that starts like a screen but does not
follow the format is logged as an error and shown as written.

## Map options

The presenter reads every choice list with `DialogChoices` (`models/`), which puts each choice's text through
the choice parsers (see [Choice formats](../../story/docs/ink-integration.md#choice-formats)). Plain choices
become buttons. Conversations (`CONVERSATION: <location_id> <description>`) and missions
(`MISSION: <start_location_id> <destination_location_id> <description> [name:value …]`) are not shown in the dialog.
The player picks them on the city map, where each is an icon over its location (a conversation's, or a mission's
start):

1. The presenter raises `HandOffShown(turn)`. The column answers `HandedOff(turn)` once every line before it is
   revealed, so the player reads the whole passage before the dialog steps aside.
2. The presenter raises `ActiveChanged(false)`, which hides the dialog panel, and `CastChanged` with nobody, so
   everyone leaves the stage before the journey. It publishes `MapOptionsOfferedEvent(story, turn, options)`, each a `MapOption` (`locations/models/`) with the story's index
   of the choice. The locations with options, and the player's location, keep their names and show the options'
   icons; every other marker fades to just its dot, and the route of the last trip fades away.
3. A click on an icon, or confirming the option selected with the keys or a controller (see
   [city-map-game.md](../../roads/docs/city-map-game.md#without-a-mouse)), publishes
   `MapOptionChosenEvent(story, turn, index)`. The session gives the option with that index, once. The presenter
   never makes the choice itself: for a conversation it publishes `ConversationChosenEvent(story, turn, index,
   conversation)`, and the conversation makes the choice once the player is there
   ([conversations.md](../../conversations/docs/conversations.md)); for a mission it publishes
   `MissionChosenEvent(story, turn, index, mission)`, carrying the `MissionChoice` with its arguments, such as its
   time limit, and the mission makes the choice once the story is safe to drive it
   ([missions.md](../../missions/docs/missions.md)). On the map, only the locations of the journey keep their
   names, with the route between them.
4. The next line starts a new dialogue. It raises `DialogueStarted()`, which clears the column, so the panel keeps
   no history of earlier dialogues, then `ActiveChanged(true)`, and publishes `MapOptionsWithdrawnEvent`. The panel
   shows again with only the new dialogue in it, and nothing on the map can be picked; the trip's route and names
   stay.

If any choice is a conversation or a mission, every choice must be one. A choice that is not, or that names a
location the world does not hold, is logged as an error and left out. So is a malformed one (no description, a mission
that starts where it ends, an argument it cannot read; see
[Choice formats](../../story/docs/ink-integration.md#choice-formats)), with the reason; it puts the list on the map
like any other, so it is never shown as a button. The story is not stopped. It only fails to go on if no option is
left to pick.

The city map (`scenes/city_map.tscn`) plays `content/stories/story/story.ink` this way, or a story a writer imported
from the start menu in its place (see
[Testing a story in the game](../../story/docs/ink-integration.md#testing-a-story-in-the-game)). Its dialog panel
sits on the right of the screen, over the map, and is only visible while the dialog is in use.

## Hookup

The city map's dialog is connected like this; repeat it for another dialog scene:

- `Presenter.LineShown(turn, line)` → `Column.ShowLine`
- `Presenter.ChoicesShown(turn, texts)` → `Column.ShowChoices`
- `Presenter.Ended()` → `Column.ShowEnd`
- `Presenter.Failed(reason)` → `Column.ShowFailure`
- `Presenter.HandOffShown(turn)` → `Column.ShowHandOff` (for stories with map options)
- `Presenter.ActiveChanged(active)` → the dialog's panel `set_visible` (for stories with map options)
- `Presenter.DialogueStarted()` → `Column.Clear` (to start each dialogue on an empty column)
- `Column.LineRevealed(turn)` → `Presenter.OnLineRevealed`
- `Column.ChoicePicked(turn, position)` → `Presenter.OnChoicePicked`
- `Column.HandedOff(turn)` → `Presenter.OnHandedOff` (for stories with map options)
- `Column.ContentGrew(duration)` → `Scroll.OnContentGrew`
- `Column.EndPressed()` → the credits screen's `Open` (see [credits.md](../../credits/docs/credits.md#on-the-city-map))

For the player's pace and the text options (as on the city map):

1. Under the scene root, beside `Presenter`, add a `Node` named `Advance` with `DialogAdvanceNode.cs` and a `Node`
   named `TextOptions` with `DialogOptionsNode.cs`.
2. `Presenter.ActiveChanged(active)` → `Advance.SetActive`
3. The dialog panel's `gui_input(event)` → `Advance.OnGuiInput`
4. `Advance.Hurried()` → `Column.Hurry`
5. `Advance.FastForwardChanged(held)` → `Column.SetFastForward`
6. `TextOptions.TextSpeedChanged(reveal, fastForward)` → `Column.SetTextSpeed`

For the debug skip (as on the city map):

1. Under the scene root, beside `Presenter`, add a `Node` named `DebugSkip` with `DialogSkipNode.cs`. It is a bus
   participant, so the bus wires it.
2. `Presenter.ActiveChanged(active)` → `DebugSkip.SetActive`
3. `DebugSkip.SkipRequested()` → `Column.SkipToMap`

To show the cast (as on the city map):

1. Under the `CanvasLayer` that holds the dialog panel (`UI` on the city map), above the panel so it draws behind it,
   add a `Container` named `Cast` and attach `DialogCastNode.cs`. Set its anchors to fill the space beside the
   panel (on the city map: left 0, top 0, right 0.6, bottom 1, offsets 0), **Mouse > Filter** to *Ignore*, and
   untick **Visible**.
2. Set `Cast.CharacterRegistry` to `res://content/characters/character_registry.tres`, and `Cast.Entry` to
   `res://scenes/dialog/cast_member.tscn` (or a scene of your own whose root implements `IDialogCastEntry`).
3. Connect `Presenter.CastChanged(members, speaker)` → `Cast.ShowCast`.
4. Connect `Presenter.ActiveChanged(active)` → `Cast.set_visible`, so the cast steps aside with the panel while a
   conversation or mission is picked on the map.

To play barks (as on the city map):

1. Under the scene root, beside `Presenter`, add an `AudioStreamPlayer` named `Bark` and attach `DialogBarkNode.cs`.
2. Set `Bark.CharacterRegistry` to `res://content/characters/character_registry.tres`.
3. Connect `Presenter.BarkRequested(turn, bark)` → `Bark.OnBarkRequested`.
4. Connect `Presenter.DialogueStarted()` → `Bark.OnDialogueStarted`, so a bark does not run on into the next dialogue.

A story that calls functions also needs the integration nodes beside `Story` (see
[ink-integration.md](../../story/docs/ink-integration.md#scenesstorytscn)). For `enter_stage`, `exit_stage` and
`clear_stage`, that is a `Node` named `StageStory` with `StageStoryNode.cs`; the bus wires it.
