# Voice lines

The **Voice Lines** editor plugin is for voice-over work on [barks](../../characters/docs/barks.md). It reads the
story's ink source and the characters' barks, and shows two tables:

- **VA Lines**: what the voice actors record. Every line a character barks, with its bark id, the words and their
  context. **Export VA sheets…** writes one CSV per role. **Export all lines…** writes every line the principal
  characters say, barked or not, for writing the barks (see [All lines](#all-lines)).
- **Integration**: what is in the game. Every bark of every character, checked against those lines. **Export
  report…** writes it as a CSV.

## Setting up

1. Build the C# project (Alt+B). The plugin, **Voice Lines** (`addons/voice_lines/`), is enabled in the project
   settings. If it was disabled, enable it under *Project → Project Settings → Plugins*.
2. Open the **Voice Lines** tab at the top of the editor, next to 2D, 3D and Script.
3. Check the fields above the tables:

   | Field | Default | Project setting |
   | --- | --- | --- |
   | **Story**: the root `.ink` file. The files it `INCLUDE`s are read too. | `res://content/stories/story/story.ink` | `voice_lines/story_root` |
   | **Characters**: the character registry whose barks are checked. | `res://content/characters/character_registry.tres` | `voice_lines/character_registry` |
   | **Excluded**: included files to leave out, relative to the story's folder, separated by commas. | `barks.ink` | `voice_lines/excluded` |

   `barks.ink` is left out because it is the writers' reference. Nothing diverts to it, so its lines never play.

The canonical root includes all four chapter folders, so sheets cover every included branch. A saved root pointing at the deleted cover-up story is migrated automatically; other
custom roots are preserved.

The campaign's tags are the ones in the principals' bark scripts (see
[barks.md](../../characters/docs/barks.md#the-bark-scripts)): every paragraph a principal speaks has one, and none warns.
Those barks are registered but not recorded yet, so the integration table lists each as **Missing file** until its clip
is added.

The tables refresh when files change, when a resource is saved and when the tab is opened. **Refresh** reads
everything again.

## VA Lines

One row per barked line, in story order: a line a character speaks with a `#bark:` tag (see
[ink-integration.md](../../story/docs/ink-integration.md#barks)). Lines without a bark tag are not listed. The **Role**
dropdown shows one character's lines.

| Column | Holds |
| --- | --- |
| **Role** | The character who speaks the line: the id before the colon. |
| **Bark Id** | The tag's value as written, e.g. `bye` or `bye-2`. It is the id that names the recording. |
| **Line** | What the character says: the text in quotes, without the quotes. When a line has no quotes, it is the whole line. |
| **Context** | The paragraph before, the line's own paragraph (marked `> `) and the paragraph after. Only paragraphs in the same knot are used. |
| **Source** | The file and line number in the ink source. |

Select a row to read its whole context below the table.

The lines are read from the source as written, not by playing the story. So every branch is listed, in the order of the
files. Tags are given to lines the way ink gives them: a tag above a line or at its end belongs to that line, and tags
at the top of a knot or stitch belong to its first line. Below the context, **Warnings** lists bark tags that are
not used. These are the same tags the game warns about while playing: a bark on narration, several barks on one line,
a tag without an id, and an unknown speaker. It also lists files that could not be read.

### The sheets

**Export VA sheets…** asks for a folder and writes `va/<role>.csv` in it for each role that barks, e.g.
`va/shepard.csv`:

```csv
Bark Id,Line,Context
bye-2,Off you go.,"The door opens.

> SHEPARD: ""Off you go.""

COURIER: ""Bye."""
```

## All lines

To write the barks, writers need everything the principal characters say, not only the barked lines. **Export all lines…** (in the VA Lines tab) asks for a folder and writes
`dialogue/<role>.csv` in it for each principal: mechanic, courier, heiress, father, treasurer and shepard. A
principal with no lines gets a sheet with only the header.

The bark scripts written from these sheets are in each principal's folder, e.g.
`content/characters/Shepard/barks.md`, with CSV sheets of the barks and of which bark each line gets in
`bark_sheets/` beside it (see [barks.md](../../characters/docs/barks.md#the-bark-scripts)).

The same sheets can be written without opening Godot:

```sh
dotnet run --project tools/VoiceLineExport
```

This writes them to `voice_lines/dialogue/`, which Git ignores. `-- --help` lists the options: `--story`,
`--out`, `--exclude` (default `barks.ink`) and `--role`. Relative paths start at the repository root.

| Column | Holds |
| --- | --- |
| **Location** | Where the line is in the story, as ink addresses it: the knot, or `knot.stitch` inside a stitch, e.g. `one_shepard.deliver_shepard`. |
| **Source** | The file and line number in the ink source, e.g. `the_promise/heiress.ink:17`. |
| **Line** | One thing the character says: the text of one quote, without its quote marks. |
| **Paragraph** | The whole paragraph the quote is in, as written, with its speaker prefix. |

```csv
Location,Source,Line,Paragraph
two_heiress,the_promise/heiress.ink:17,"Oh, it's you. Hello.","HEIRESS: The girl pauses her activity. ""Oh, it's you. Hello."" She hops off the chair and beckons the courier in. ""I need you to do something."""
two_heiress,the_promise/heiress.ink:17,I need you to do something.,"HEIRESS: The girl pauses her activity. ""Oh, it's you. Hello."" She hops off the chair and beckons the courier in. ""I need you to do something."""
```

The lines are read from the source the same way as the VA lines: every branch, in the order of the files. A
paragraph is the character's when its speaker prefix names them. Each quote in it (`"…"` or `“…”`) is a row of
its own, because separate quotes are separate things said. These give no rows:

- the character's paragraphs without quotes, since they only describe what the character does or thinks (`COURIER:
  The courier nods.`, `COURIER: 'I can see why,' Red thinks`);
- narration;
- lines of other characters, such as the reporter.

Ink logic inside a quote (`{Hi|Hello}`) stays as written.

## Integration

One row per bark per character. That is every bark a line uses, plus, with **Show unused** ticked, every bark a
character has that no line uses. The line above the table counts the rows of each status.

| Column | Holds |
| --- | --- |
| **Character** | Whose bark it is: the speaker of the lines. |
| **Bark Id** | The registered id, or the id as written when the bark is missing or the tag is dynamic. |
| **Status** | See below. |
| **Used** | How many lines bark it. Hover to see where. |
| **Requested** | The variations those lines ask for: `random` for `#bark: bye`, and a number for `#bark: bye-2`. |
| **Variations** | How many recordings can play. More than one means the bark has variations. |
| **Source** | The bark's resource. Hover for its full path and who else uses it. |
| **Details** | What is wrong, in words. |

The status is the worst one that applies:

| Status | Means |
| --- | --- |
| **Missing bark** | A line barks an id the speaker has no bark for, so nothing plays. Register it on the character. |
| **Missing file** | The bark lists a recording whose file is gone, or it has no recordings at all. |
| **Missing variation** | A line asks for a variation the bark does not have, such as `bye-5` when `bye` has three, or `bye-0`. The game plays the nearest one instead. |
| **Dynamic** | The tag holds ink logic (`#bark: {greeting}`), so which bark plays is only known while playing. |
| **Shared** | It plays, but other characters use the same recordings, such as the placeholder library in `content/characters/_general/barks/`. |
| **OK** | It plays, from recordings of the character's own. |
| **Unused** | The character has the bark, but no line uses it. If two barks have the same id, the later one is unused and **Details** says so. |

Ids are matched the way the game matches them: in any capitalisation, with an exact match winning.

**Export report…** asks for a folder and writes `bark_integration.csv` in it. It has the columns above, plus
**Lines** (where the bark is used) and **Has Variations**. Unused barks are only in the report while **Show unused**
is ticked.

## Where exports go

Sheets and reports are UTF-8 CSV with a byte order mark, so Excel and Google Sheets open them correctly. A field with
a comma, a quote or a line break is quoted. The export dialog starts in the last folder you used
(`voice_lines/export_folder`, `res://voice_lines` at first). That folder can be outside the project.

When the folder is inside the project, the plugin and `tools/VoiceLineExport` put a `.gdignore` in it. Without one,
Godot would import the CSVs as translations and fail. The `voice_lines/` export folder holds generated data, so
`.gitignore` leaves it out of commits.

## Code

| Where | What |
| --- | --- |
| `models/InkSourceScanner` | Reads a story's paragraphs and their tags from its source, following `INCLUDE`s. It skips comments, logic, choices and condition lines. |
| `models/BarkLines`, `VoiceScript` | Turn the tagged paragraphs into `BarkLine`s per role, with context. They use `DialogLines.Read` and `Barks.Read`, as the game does. |
| `models/DialogueLine`, `DialogueScript` | Turn the paragraphs into a `DialogueLine` per quote the principals say, with its location, source and paragraph, and write the sheets of [All lines](#all-lines). |
| `models/BarkCatalog` | What the characters have: each bark's recordings, and whether each file is there. `Find` matches ids like `CharacterResource.GetBark`. |
| `models/BarkIntegrationReport` | The rows and statuses. |
| `models/Csv` | The CSV writer. |
| `nodes/VoiceLinesEditorPlugin` | The plugin. It reads the settings, the story and the registry, writes the exports, and feeds the screen through its `VoiceLinesRead`, `SettingsRead` and `Message` signals. |
| `nodes/VoiceLinesScreen` | The main screen. It asks the plugin to read, save settings and export, through its own signals. |
| `dto/VoiceLinesDto` | Carries the script, the report and the principals' lines from the plugin to the screen. |
| `tools/VoiceLineExport` (repository root) | The command-line export of [All lines](#all-lines). It uses the same models. |

The models are tested in `tests/InteractiveFiction.Domain.Tests/voice/models/`, including against the game's own
stories. `tests/godot/voice-lines-editor-verification.tscn` checks the plugin in the editor (see the
[Godot verification README](../../../tests/godot/README.md)).

A missing recording loads as an empty clip slot, so the plugin asks the bark's own `.tres` which files it names
(`ResourceLoader.GetDependencies`). This only works for a bark saved in its own file. For a bark embedded in a
character's resource, a missing file shows as an empty slot instead.
