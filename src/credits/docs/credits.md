# Credits

The story ends on **The End**, a button under its last line. Pressing it fades in the credits over the map: white on
black, like the [chapter screens](../../chapters/docs/chapters.md), with the credits' own track crossfading in over
whatever played. The game's title shows in large bold letters, with *a game by* smaller under it, and holds there.
Then the credits move up, quickly and easing in and out, to a full page for each person who worked on the game: their
role in bold above their name on one half, and their images on the other. The sides swap with every page, the first
with its text on the left. As a page comes into place, it plays its pairs of an image and a sound in turn: the image
fades in, crossfading from the one before (or to blank, for a pair without an image), and the sound plays. The pair
shows for the longer of its sound and its own minimum, then pauses for its delay before the next pair. After the last
pair's delay, the page moves on, its image moving off with it. Once the last page is done, the credits fade out
and the game goes back to the start menu, whose theme crossfades back in. Accept (Enter, Space, the controller's A) or
a click while the credits show cuts them short and goes to the fade-out. The start menu's **Credits** button shows
them too.

## Editing the credits

The credits are `content/credits/credits.tres`, a `CreditsResource`. Open it in the Inspector:

| Category | Field | |
| --- | --- | --- |
| Heading | **Title** | The game's title, in large bold letters. *The Price of Freedom*. |
| | **Subtitle** | The smaller line under it. *a game by*. |
| People | **People** | A `CreditResource` per person, in the order their pages show. |
| Music | **Music** | The credits' track. Import it with **Loop** on. Left empty, the music playing goes on, with a warning. |

Each `CreditResource` has:

| Category | Field | |
| --- | --- | --- |
| Credit | **Role** | In bold above the name, such as *Writing*. A person without a role shows the name alone. |
| | **Name** | Who they are. An entry without a name is left out, with a warning in the output. |
| Pairs | **Pairs** | A `CreditPairResource` per moment of their page, played in turn once it is in place. Left empty, the page holds for the roll's **Credit Hold Seconds**. |

Each `CreditPairResource` has:

| Category | Field | Default | |
| --- | --- | --- | --- |
| Pair | **Image** | | The image on the other half of the page, kept in proportion and centred. It fades in, crossfading from the pair before. Left empty, that half fades to blank. |
| | **Sound** | | What plays as the pair starts, on the `Voice` bus. Left empty, the pair is silent. |
| | **Minimum Seconds** | 4 s | The least time the pair shows. With a sound, it shows for the longer of the sound and this, so a value shorter than the sound never cuts the sound off. |
| | **Delay** | 1 s | The pause after the pair, before the next pair, or, after the last, before the next credit moves in. |

A page shows its image half only if one of its pairs has an image.

Text is trimmed. The resource comes with placeholder entries to fill in.

The voice artists' pages have a pair per character they voiced, in the order their **Role** names them, each with the
first take of a bark from `content/characters/<Character>/barks/audio/` as its sound, no image yet, and the default
minimum and delay.

| Credit | Role | Samples |
| --- | --- | --- |
| Tiffany Jane | Red & Suzy | Courier `delivery_for_you`, Heiress `it_was_perfect` |
| Dre Ayala | Damon & Abel | Mechanic `backstabbing_bastards`, Shepard `a_mercy` |
| Matthew Chang | David | Father `trying_to_speak` |
| Mike Harrison-Wood | Harold | Treasurer `cost_of_cover_up` |

## How it works

```
StoryNode ── StoryEndedEvent ──► DialogNode (Presenter) ── Ended ──► DialogColumnNode.ShowEnd
  The End fades in under the text and takes the focus
DialogColumnNode ── EndPressed (once) ──► CreditsScreenNode.Open
  ── CreditsShownEvent, MusicPlayRequestedEvent(background, credits)
  ── PeopleChanged → People, Roll, Voice; Opened → AnimationPlayer "open"   the screen and the title fade in
  animation_finished("open") ── RollStarted ──► CreditsRollNode.Start          the title holds
  CreditsRollNode ── CreditShown(credit) ──► CreditsScreenNode.OnCreditShown   the page is in place
  CreditsRollNode ── PairStarted(credit, pair) ──► CreditVoiceNode.PlayPair, CreditsListNode.ShowPair
    ◄── Heard(credit, pair) ── CreditVoiceNode                                  the pair's sound has played
  CreditsRollNode ── Finished ──► OnRollFinished, or Accept/click (Skip)
  ── Closing → AnimationPlayer "close", Voice.Silence                         the screen fades out
  animation_finished("close") ── CreditsEndedEvent(skipped), SceneChangeRequestedEvent(start menu)
```

- `CreditsSequence` (`models/`) is where the credits are: hidden, opening, rolling, closing or done. Each signal
  is a step of it. A step that does not fit where the credits are does nothing. So the credits open once (a second
  press of The End is ignored), a skip only counts while they show (the press that opened them never does), a
  roll's end after a skip changes nothing, and the start menu is asked for once.
- `CreditsReel` (`models/`) is where the pages are. Page 0 is the title, then a page per person. The title holds for
  **Title Hold Seconds**; each move to the next page takes **Transition Seconds**, easing in and out. On a person's
  page each pair shows for its own minimum, and until its sound has been heard, then pauses for its delay; a page
  without pairs holds for **Credit Hold Seconds**. Once the last page is done, the credits are over. A late answer,
  for a pair no longer showing, is ignored, since each names its credit and pair.
- `GameCredits.Of` (`models/`) reads what the designer wrote: it trims the text, and leaves out an entry without a
  name, with a warning. It tells where each person kept was written, so the screen hands each page its own pairs.
  `GameCredits.IsMirrored` swaps the sides with every page.
- `CreditImageNode` (`nodes/`) is the image half's picture: it draws its image kept in proportion and centred, and
  crossfades to the next, or to blank, over its **Fade Seconds** (0.3 s), drawing both itself. A page moving off keeps
  its last image.
- The credits' track plays on the `background` channel of the game's music ([music.md](../../music/docs/music.md)), so
  it crossfades with the map's or the start menu's theme, and back to the start menu's once the credits are over.
- `CreditsShownEvent`, `CreditShownEvent(Position, Name)` per page and `CreditsEndedEvent(Skipped)` show in telemetry
  when the credits ran, who showed when, and whether they were cut short.

The flow does not depend on connection order: every step goes through the sequence and the reel, and the voice's
answer names the credit it is for, so it works the same with deferred connections.

## Scenes

| Scene | Root | |
| --- | --- | --- |
| `scenes/credits/credits_screen.tscn` | `CreditsScreenNode` | **Credits** = `credits.tres`. `Background` (black `ColorRect` that takes the mouse), `Roll` (`CreditsRollNode`, clips its contents) with `Header` (`Title`, Blinker SemiBold 64, and `Subtitle`, Blinker Light 40) and `People` (a `VBoxContainer` with separation 0 and `CreditsListNode`, **Entry** = `credit_entry.tscn`), `Voice` (`CreditVoiceNode`, an `AudioStreamPlayer` on the `Voice` bus), and an `AnimationPlayer` with `open` and `close`. |
| `scenes/credits/credit_entry.tscn` | `CreditEntryNode` | A page, which expands to the roll's height. `Text` (a `VBoxContainer` with `MirroredPlacementNode`, the left half) with `Role` (Blinker Bold 48) and `Name` (Blinker Regular 40), white and centred, and `Image` (a `Control` with `MirroredPlacementNode`, the right half) with `Picture` (a `CreditImageNode`, **Fade Seconds** 0.3). Mirrored, the two halves swap. |

The screen starts hidden and shows itself as it opens. `Roll` lays out only its two children, each across its whole
width: the header centred on the first page, and the list a page below it, a page per person.

Each scene is wired inside itself, so a designer can change the look and the timing without code:

| Scene | Connection |
| --- | --- |
| credits screen | `TitleChanged(title)` → `Roll/Header/Title.set_text` |
| | `SubtitleChanged(subtitle)` → `Roll/Header/Subtitle.set_text` |
| | `PeopleChanged(people)` → `Roll/People.ShowCredits`, `Roll.ShowCredits` and `Voice.ShowCredits` |
| | `Opened()` → `AnimationPlayer.play`, extra argument `"open"` |
| | `RollStarted()` → `Roll.Start` |
| | `Closing()` → `AnimationPlayer.play`, extra argument `"close"`, and `Voice.Silence` |
| | `AnimationPlayer.animation_finished` → `OnAnimationFinished` |
| | `Roll.CreditShown(credit)` → `OnCreditShown` |
| | `Roll.PairStarted(credit, pair)` → `Voice.PlayPair` and `Roll/People.ShowPair` |
| | `Voice.Heard(credit, pair)` → `Roll.OnHeard` |
| | `Roll.Finished()` → `OnRollFinished` |
| credit entry | `RoleChanged(role)` → `Text/Role.set_text` |
| | `RoleShown(shown)` → `Text/Role.set_visible` |
| | `NameChanged(name)` → `Text/Name.set_text` |
| | `ImageCleared()` → `Image/Picture.Clear` |
| | `ImageChanged(image)` → `Image/Picture.ShowTexture` |
| | `ImageShown(shown)` → `Image.set_visible` |
| | `MirroredChanged(mirrored)` → `Text.OnMirroredChanged` and `Image.OnMirroredChanged` |

### Timing

| | Default | |
| --- | --- | --- |
| `open` | 4.0 s | The screen fades in over 0–1.0 s, the title over 1.0–1.8 s and the subtitle over 2.0–2.8 s. The title hold starts at 4.0 s. |
| `Roll` **Title Hold Seconds** | 2 s | How long the title holds, centred, once the screen has faded in. |
| `Roll` **Transition Seconds** | 0.5 s | How long the move from one page to the next takes; it eases in and out. |
| `Roll` **Credit Hold Seconds** | 4 s | How long a person's page without pairs holds. A page with pairs takes as long as its pairs: each the longer of its sound and its **Minimum Seconds**, then its **Delay**. |
| `Image/Picture` **Fade Seconds** | 0.3 s | How long a pair's image takes to fade in, crossfading from the pair before. |
| `close` | 1.0 s | The screen fades out; then the game goes to the start menu. |

The screen's **Open Animation** and **Close Animation** name the animations it listens for, and **Start Menu Scene**
names where it goes once done. **Open On Setup** opens it by itself once its scene is wired to the bus (see
[From the start menu](#from-the-start-menu)).

### On the city map

`scenes/city_map.tscn` has the credits screen instanced as `CreditsScreen` under its `Screens` layer, after the chapter
screens so it draws over them. For another scene that plays a story to its end:

1. Under a `CanvasLayer` above the dialog's (on the city map, `Screens`), instance
   `res://scenes/credits/credits_screen.tscn`. It is a bus publisher, so the bus wires it.
2. Connect the dialog column's `EndPressed()` → `CreditsScreen.Open` (on the city map,
   `UI/DialogPanel/Scroll/Margin/Column`).

### From the start menu

The start menu's **Credits** button opens `scenes/credits/credits.tscn`, a scene of its own: a black `Background`
under an instance of the credits screen with **Open On Setup** ticked. The bus calls the screen's `OnBusSetup` once
the scene is wired and every node is ready, and the screen then opens as it would on The End. Once the credits are
over, or cut short, they go back to the start menu.

No scene holds a scene that holds it. The start menu holds the credits as the scene its button opens, and the city map
holds the credits screen. The credits go back to the start menu by its path, **Start Menu Scene**, as the pause menu
does (see [No dependency loop](../../menu/docs/pause-menu.md#no-dependency-loop)):

```
start_menu → credits ──┐
           → city_map ─┴→ credits_screen
credits_screen ··· "res://scenes/start_menu.tscn" (a path, not a dependency)
```

`tests/godot/menu-verification.tscn` fails on a dependency loop, or if the credits reach a game scene.

## Verification

`tests/godot/credits-verification.tscn` plays `tests/godot/credits_story.ink.json` to its end on the city map,
through the main scene, presses The End and follows the credits back to the start menu, then does it again and cuts
them short. Last, it opens them with the start menu's Credits button, cuts them short and comes back to the menu. It
shows credits of its own, built in code with pairs of images and audio clips, and a track, rather than `credits.tres`. It runs
once with the scenes' connections as they are and once deferred (see
[tests/godot/README.md](../../../tests/godot/README.md#credits-verification)). The models are covered by
`tests/InteractiveFiction.Domain.Tests/credits/models/`.
