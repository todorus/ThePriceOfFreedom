# Character barks

A bark is a short voice clip a character says with a line, such as a greeting or a sigh. Writers ask for one by its
id on the character's line (`#bark: bye`, or `#bark: bye-2` for the second variation; see
[ink-integration.md](../../story/docs/ink-integration.md#barks)); the character's resource says which clips those are.

## The placeholder library

`content/characters/_general/` holds placeholder recordings, numbered per variation: `Bye 1.wav`, `Bye 2.wav`,
`Bye 3.wav`. Each set is an `AudioBarkResource` in `content/characters/_general/barks/`, named after the file name
without its number, in snake case (`Alrighty Then 1.wav` and `Alrighty then 2.wav` are `alrighty_then.tres`), with
its clips in the order of their numbers. The sets are shared: changing `bye.tres` changes it for everyone who has it.
Only the Reporter's **Barks** lists them now, all 19; the principals have [barks of their own](#the-principals-barks).
The [bark test](../../story/docs/ink-integration.md#barks) and the examples in `barks.ink` still bark these ids for the
Courier, the Mechanic and the Shepard, so in the game those lines play nothing and warn.

## The bark scripts

The real barks are written but not yet recorded. Each voiced character has a recording script beside their resource,
written from everything they say in the story ([All lines](../../voice/docs/voice-lines.md#all-lines)):

| Character | Script | Barks |
| --- | --- | --- |
| Courier | [`content/characters/Courier/barks.md`](../../../content/characters/Courier/barks.md) | 40 |
| Mechanic | [`content/characters/Mechanic/barks.md`](../../../content/characters/Mechanic/barks.md) | 36 |
| Heiress | [`content/characters/Heiress/barks.md`](../../../content/characters/Heiress/barks.md) | 40 |
| Treasurer | [`content/characters/Treasurer/barks.md`](../../../content/characters/Treasurer/barks.md) | 39 |
| Shepard | [`content/characters/Shepard/barks.md`](../../../content/characters/Shepard/barks.md) | 40 |
| Father | [`content/characters/Father/barks.md`](../../../content/characters/Father/barks.md) | 6 wheezes |

Each script has a voice profile to direct the actor, the barks (id, line, direction and the story line it comes
from) and a coverage table that gives every paragraph the character speaks in exactly one bark, since ink plays one
bark per line. A paragraph with several quotes takes the bark of the first, unless a later one carries the paragraph.
Each bark is a single recording, without variations, and a character has at most 40 of them; the Father, who only
wheezes, has a handful.

The same script is in two CSV sheets in the character's `bark_sheets/` folder (e.g.
`content/characters/Shepard/bark_sheets/`), for spreadsheets and recording sessions:

| Sheet | One row per | Columns |
| --- | --- | --- |
| `barks.csv` | bark to record | **Bark Id**, **Line**, **Direction**, **Scene** (the one scene its take is recorded for: the scene of its paragraphs, or, when they are in several, `Private meeting` for one that plays both with a corpo and with Damon, else the scene of the line it comes from, else the scene most of them are in), **From** (the `file.ink:line` it comes from, or `new`), **Lines Covered** (how many paragraphs take it) |
| `bark_lines.csv` | paragraph the character speaks in the ink, in story order | **Location** as in the [All lines](../../voice/docs/voice-lines.md#all-lines) export, **Scene**, **Source** as in that export, **Line** (the paragraph's lines from that export, joined with ` / `), then **Bark Id** and **Bark Line** |

The **Scene** tells the actor where a line is said, since the tone changes with it. It follows from the Location:

| Scene | Location |
| --- | --- |
| Boardroom | The board's meeting that opens a chapter: `one_intro.boardroom`, `two_intro.boardroom`, `three_intro`, `four_intro` |
| Boardroom - Emotional | The Heiress breaking down in the chapter three meeting: `the_price/intro.ink:45`, `:57`, `:107`, `:115`, `:131`, `:143` and `:155`; and her tantrum in the chapter four meeting: `the_betrayal/intro.ink:228` |
| TV interview | The Shepard on the news before the chapter three meeting: `the_price/intro.ink:13` and `:21` |
| With Damon | The garage at the start and end of a chapter: `*_mechanic`, `chapter_*.close` |
| With Damon - Emotional | Where Red breaks down at the end of chapter four: `the_betrayal/chapter_four.ink:33`, `:49`, `:63`, `:75` and `:89` |
| Private meeting - Emotional | The Heiress, small and quiet, in her chapter three meeting: `the_price/heiress.ink:15`, `:27`, `:36`, `:73`, `:85` and `:99`; and learning the truth about her father in chapter four: `the_betrayal/heiress.ink:380`, `:392`, `:404`, `:418` and `:438` |
| Private meeting | Everything else: a corpo's own meeting with the courier, the delivery and its outcome |

A bark is one recording, so its paragraphs are either all emotional or none of them are: a
paragraph that needs the other tone takes another bark.

The Mechanic's sheets have no Scene column: Damon is always with Red, so his lines are all at the garage.
`StoryVoiceScriptTests` checks every sheet's scenes against this table.

They are UTF-8 CSV with a byte order mark, like the Voice Lines exports. The folder has a `.gdignore`, or Godot would
import the sheets as translations and fail; keep the character's resources and recordings out of it, since Godot does
not see anything inside.

To collect all characters' sheets in one folder, run from the repository root:

```sh
dotnet run --project tools/CollectBarkSheets
```

This copies the CSVs into `content/characters/bark_sheets/`, prefixed with the character's role (for example,
`Courier_barks.csv` and `Courier_bark_lines.csv`). The collection is ignored by Git and has a `.gdignore`.
Edit the originals in each character's folder, then rerun the command to refresh the copies. It discovers new
characters automatically and removes stale CSVs after copying all current sheets successfully; non-CSV files
are preserved. The collection folder is generated output, so do not edit or store other CSVs there.

## The principals' barks

Every bark in a principal's `barks.csv` is registered on them, though none is recorded yet: an `AudioBarkResource`
in a `barks` folder beside the character, named after its id (`content/characters/Shepard/barks/sit_down.tres`),
with **Id** set and **Clips** empty. The character's **Barks** lists them in the order of the sheet, and nothing else.
The story's tags are those of the coverage tables, so every line a principal speaks already asks for its bark. Until
it is recorded, it plays nothing and the game warns once per bark (`the bark 'sit_down' of 'shepard' has no clips`);
the dialog goes on as usual.

To add a recording, put the clip in the same `barks` folder (`content/characters/Shepard/barks/Sit Down.wav`) and
add it to that bark's **Clips**. The Voice Lines plugin's [Integration](../../voice/docs/voice-lines.md#integration)
table shows the barks still waiting for one as **Missing file**.

## Registering a bark

A bark is an `AudioBarkResource`:

| Field | Holds |
| --- | --- |
| **Id** | The id writers use, e.g. `bye`. Only unique per character, matched in any capitalisation (an exact match wins). Don't end it in `-` and a number: that reads as a variation. |
| **Clips** | The variations, in order: the first is `bye-1`. Empty entries are skipped. |

To add a variation to a placeholder set, add the wav to `_general/` with the next number and append it to the set's
**Clips**. To give one character a voice of their own:

1. Put the clips beside the character, in a `barks` folder: `content/characters/Shepard/barks/Bye 1.wav`, …. Godot
   imports `.wav`, `.ogg` and `.mp3`.
2. Create an `AudioBarkResource` there (`content/characters/Shepard/barks/bye.tres`), set **Id** to `bye` and add the
   clips to **Clips**.
3. In the character's resource (`content/characters/Shepard/shepard.tres`), under **Voice**, replace the shared `bye`
   in **Barks** with it. If both stay, the first in the list wins.

The folders and file names are a convention to keep clips easy to find; the game only goes by each entry's **Id**.

`CharacterResource.GetBark(id)` gives the bark, or `null`. Barks are presentation data, like the
[representation](portraits.md): they are not copied to `Character`, and the dialog's `DialogBarkNode` reads them off
the [character registry](portraits.md) (see [dialog-view.md](../../dialog/docs/dialog-view.md#barks)). A bark a story
asks for that the character does not have, or that has no clips, plays nothing and logs a warning, so writers can tag
lines before the clips are recorded.

## Voice-over

The **Voice Lines** editor plugin lists every barked line per role, with its context. It exports a CSV sheet per role
for the voice actors. It also checks every character's barks against those lines and reports missing barks, missing
files and missing variations. To write the barks, it also exports everything the principal characters say, barked or
not, one CSV per character. The same export runs from the command line: `dotnet run --project tools/VoiceLineExport`.
See [voice-lines.md](../../voice/docs/voice-lines.md).
