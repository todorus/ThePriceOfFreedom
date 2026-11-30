# Ink stories and the game world

Writers write stories in [ink](https://www.inklestudios.com/ink/). A story reads and changes the game world
through **external functions**, such as `item_amount("innkeeper", "gold")` or `give_item("hero", "key", 1)`. No
single node knows every function. Each feature binds its own, next to its world extensions, and the story
feature knows no feature at all.

The runtime is inkle's ink engine 1.2 (the `Qyl27.Ink.Engine` NuGet package, a fork that publishes the official
engine). It is plain .NET, so the story models and every feature's functions are unit tested against real
compiled stories.

## For writers

Write the story in inky. Declare every function the story uses with `EXTERNAL`, then export it with
**File > Export to JSON** and save it as `<name>.ink.json` in the project. Ids are the ones the designer gave
time slots, locations, characters and item types (see [schedules.md](../../world/docs/schedules.md) and
[inventories.md](../../items/docs/inventories.md)).

Every function the game offers is declared, and documented, in
[`content/stories/story/functions.ink`](../../../content/stories/story/functions.ink): a comment before each one says what it does
and returns. A **holder** is anything with an inventory: a character or a location, by id.

Include `functions.ink` at the top of the story, instead of declaring the functions one by one:

```ink
INCLUDE functions.ink
```

Each story is a folder in `content/stories/` with its own copy of `functions.ink` beside its main file, so inky finds
it; a test checks every copy matches `story`'s. The include is resolved when the
story is exported, so the `.ink.json` stands alone. A story only needs the functions it calls to be bound;
declaring the others costs nothing. A test checks that `functions.ink` declares exactly the functions the game
binds, so add a new function there, with its comment, when a feature binds one.

### Variables the game sets

Some outcomes reach a story as **variables** rather than functions: the game sets them while the story is suspended,
before it goes on, such as `mission_deadline_met` after a mission's drive
([missions.md](../../missions/docs/missions.md#the-outcome)). Ink can only set a variable the story declares, so each
one is declared, and documented, in
[`content/stories/story/variables.ink`](../../../content/stories/story/variables.ink), and every story
includes it beside `functions.ink`:

```ink
INCLUDE functions.ink
INCLUDE variables.ink
```

As with `functions.ink`, each story folder has its own copy. The file has two parts, split by a marker line,
`// ---- This story's own variables: … ----`. Above it are the variables the game sets: a test checks that part of
every copy matches `story`'s (and the copy beside `tests/godot/mission_story.ink`), that every story includes
the file, and that it declares exactly the variables the game sets. Below it, each story declares its own global
variables, those only the story sets, such as the cover-up's `delivery`. They may differ from story to story, but
may not reuse the name of a variable the game sets. Read the variable like any other (`{mission_deadline_met: …|…}`); the value it is declared
with is what the story reads until the game first sets it, so a story can be tried in Inky as it is. A story that
does not declare a variable the game sets still goes on: the game logs a warning naming the `VAR` line to add.

### The syntax reference

[`content/stories/story/syntax.ink`](../../../content/stories/story/syntax.ink) shows the syntax the game
reads in a story, as a short script of its own: who is speaking ([Speakers](#speakers)), conversations and missions
([Choice formats](#choice-formats)), reading a mission's outcome, and the functions a scene calls around them
(`move_character`, `enter_stage`, `location_name`…). Its comments sum up the rules; its examples are real, so copy
what you need into a scene. Like `barks.ink` for barks, it is there to read, and to play in Inky.

No story includes it, so nothing depends on it and it never plays in the game. Every story folder keeps a copy beside
its `functions.ink` and `variables.ink`, which it includes as a story would. A test checks every copy matches
`story`'s, that nothing includes it, and plays it against the game's functions to check every example does what
its comment says.

Inky plays a story without the game, so none of these functions is bound there. `functions.ink` gives each one a
fallback that Inky runs instead. The fallbacks ignore the world: names show the id (`location_name("garage")`
reads `garage`), `current_slot()` reads `now`, questions answer 0, false or "", and changes do nothing. Inky is for
reading the text and trying the choices. To play the story against the real world, use **Import ink JSON…** in the
game (see below). The game never runs the fallbacks: there, a function it does not bind still stops the story.

A story can be split over several files and folders. Open and export the main file, the one that includes the rest.
Ink resolves every `INCLUDE` from the main file's folder, also in an included file in a subfolder. So
`the_cover_up/chapter_one.ink` includes its intro as `INCLUDE the_cover_up/intro.ink`, not `INCLUDE intro.ink`.
Knot names are shared by every file, so two files cannot both have a `=== boardroom ===`.

For example:

```ink
INCLUDE functions.ink

It is {slot_name(current_slot())}. {character_name("innkeeper")} is at {location_name(location_of("innkeeper"))}.
{has_item("hero", "gold"): You have {item_amount("hero", "gold")} gold.|Your purse is empty.}
* [Pay for a room]
  ~ move_item("hero", "innkeeper", "gold", 2)
  You get a key.
  ~ give_item("hero", "room_key", 1)
* [Wait for the evening]
  ~ advance_time(1)
  {is_at("innkeeper", "tavern"): The innkeeper is still here.|The innkeeper has gone home.}
* [Ask the innkeeper to step outside]
  ~ move_character("innkeeper", "street")
  ~ move_character("hero", "street")
  You follow the innkeeper out.
```

- **An unknown id stops the story.** A typo such as `item_amount("hero", "glod")` does not read as 0. The story
  fails with a `StoryFailedEvent` naming the problem, and its changes are thrown away.
- **Changes are kept** in the game world, so every later story, and every other part of the game, sees them.
- Names and schedules are authored data. Stories read them but cannot change them. Stories do change where
  characters are, with `move_character`.

### Time

The game world keeps the time as a count of time slots, starting at 0. The current slot is the count modulo the
number of slots in a day, and the day is the count divided by it. With `morning`, `afternoon` and `evening`, time 4
is the afternoon of day 1. `advance_time(1)` moves on one slot, and after the last slot comes the first slot of the
next day. Only stories move time.

`location_of` and `is_at` answer for now. `location_of_at_time` and `is_at_time` answer for a given slot of the
day, whatever the time. A function that asks about now fails the story if the day has no slots.

### Where characters are

The designer chooses, in the game's gameplay settings (see [schedules.md](../../world/docs/schedules.md)), whether
characters follow a daily schedule:

- **Schedules off (the default).** A character is at their start location until a story moves them, and then stays
  where the story put them, however much time passes. `location_of_at_time` gives that same location for every slot.
- **Schedules on.** A character is where their schedule puts them. `move_character` overrides the schedule for the
  rest of the current slot only: once time moves on, the character is back on their schedule.
  `location_of_at_time` gives the move for the current slot and the schedule for every other slot.

`move_character` and `advance_time` see each other within a read. Moving a character and then moving time on ends
the move straight away when schedules are on; moving time on first and then the character makes the move hold for
the new slot.

### Speakers

Start a paragraph with a character's id and a colon to make that character its speaker. Without a prefix, the
paragraph is narration.

```ink
CLAIRE: Claire looks pensive, but then suddenly speaks up "I hope I can trust you with this" and locks her gaze upon you.
```

- **The prefix is not shown.** The player reads the text after it. The id is the character's, in any
  capitalisation: `CLAIRE:`, `Claire:` and `claire:` are the same.
- **Text in quotes is speech** and is shown in bold white; everything else is narration, in a slightly off-white,
  whether or not the paragraph has a speaker. Use straight (`"…"`) or curly (`“…”`) quotes.
- **Who is in the scene is who has spoken.** A character's full sprite fades in beside the dialog the first time
  they speak, or enters the stage (see below), and stays until they leave it or the dialogue ends. The one speaking is in full
  colour, the others are greyed; during narration everyone is in full colour. Everyone leaves the stage when the
  story hands over to the map, before the journey, and on a `CHAPTER` or `POWERSHIFT` line, as its screen comes on
  ([chapters.md](../../chapters/docs/chapters.md)), so what comes after starts with nobody. Let a character speak, even just a line of narration with their
  prefix, to bring them in.
- **Only characters count.** A prefix that names no character, such as `Note:` or a typo like `CLAIRR:`, is shown
  as written, as narration, and a warning names it in the log.

See [dialog-view.md](../../dialog/docs/dialog-view.md#speakers) for how it is shown.

### Barks

A bark is a short voice clip that plays with a line the speaker says, such as a greeting or a sigh. Tag the
speaker's line with `#bark:` and the bark's id, **above the line or at its end**:

```ink
#bark: hello
SHEPARD: "I didn't expect you would come."

SHEPARD: "Off you go, then." #bark: bye-2
```

A bark can have several recordings, its **variations**: `bye` has three. `#bark: bye` plays one of them at random;
`#bark: bye-2` plays the second. The principals (Courier, Father, Heiress, Mechanic, Shepard and Treasurer) have barks
of their own, listed in their bark scripts, which are not recorded yet: they play nothing and warn until they are
(see [barks.md](../../characters/docs/barks.md#the-principals-barks)). The Reporter has the placeholder barks below;
the number after each is how many variations it has:

| | | | |
| --- | --- | --- | --- |
| `alrighty_then` 2 | `another_time` 2 | `bye` 3 | `bye_bye` 2 |
| `bye_bye_now` 2 | `fair_well` 2 | `good_bye` 3 | `hello` 2 |
| `hey` 3 | `hi` 2 | `hiyah` 4 | `howdy` 1 |
| `is_that_so` 3 | `no` 3 | `thank_you` 3 | `thanks` 3 |
| `what_should_i_do` 1 | `what_to_do` 2 | `when_we_next_meet` 3 | |

- **The speaker barks.** The id names one of the barks registered on the speaking character (see
  [barks.md](../../characters/docs/barks.md)), so the same id can mean a different clip for each character.
  The id is matched in any capitalisation, and the space after the colon is optional.
- **Above or at the end, never below.** Ink gives a tag to the line it ends or the line under it. A tag on its own
  line *below* a line belongs to the next line, so it would bark one line late.
To hear them, import `content/stories/bark_test/story.ink.json` from the start menu (see
[Testing a story in the game](#testing-a-story-in-the-game)): each choice of its hub is a scene that barks one way
(random variations, every variation, numbers out of range, where the tag goes, tags with logic, the whole library,
and the mistakes that warn in the log). For a reference to copy from while writing, `content/stories/story/barks.ink`
lists the library and the rules in a comment, with working examples in a knot (`bark_reference`) the story never
diverts to.

- **Variations count from 1**, like the file names: `bye-1` is `Bye 1.wav`. A number past the last is the last
  (`bye-9` plays the third), and `bye-0` is the first. Without a number, each line picks afresh, so two `#bark: bye`
  lines in a row may differ. The number is what follows the last `-`; spaces around it are fine (`bye - 2`).
- **One bark per line.** With several, the first plays and a warning names the others. A tag without an id is
  skipped with a warning.
- **Only speakers bark.** A bark on narration, a line with no speaker prefix, plays nothing and is warned about.
- **A bark the speaker does not have plays nothing.** The line is shown as usual and a warning names the bark, so
  barks can be written before their clips are recorded.
- A new bark cuts off the one playing, and the bark goes quiet when a new dialogue starts.
- **Let every bark finish.** The dialog reads on as soon as a line is shown, so the next speaker's bark would cut
  this one off. In the campaign, follow every barked line with a Continue:

  ```ink
  #bark: hello
  SHEPARD: "I didn't expect you would come."

  + [Continue]
  -
  ```

  Inside a multi-line `{…}` block a `-` starts the next branch, so write `-> pause ->` under the line instead: the
  `pause` knot in `story.ink` offers the same Continue and comes back. A scene's last line waits for a Continue too
  before the story goes to the map or a chapter screen, or the dialog is gone before it is read.
  `CampaignStoryTests` plays the complete routes and fails on a bark that is cut off or a scene that is left at once.
- Tags can hold logic: `#bark: {mood}` barks whatever `mood` holds, and `#bark: bye-{visits}` picks a variation. A `#` in the text always starts a tag, so the
  text itself cannot contain one.
- Tags at the top of a knot belong to the knot's first line too, so a bark there plays with it. In Inky, tags
  show under the text and nothing plays.

### Location music

A scene set at a location can play that location's background track over the map music. Tag its first line with
`#bgm_` and the location's id, on a line of its own above it, and `#bgm_stop` for a scene set where there is no track:

```ink
#bgm_garage
#bark: red_you_there
MECHANIC: "Red? You there?"
```

The track fades in, the one playing fades out, and it loops until another `#bgm_` tag, `#bgm_stop`, the map, the
story's end or a change of scene stops it. The tracks are `garage`, `high_garden`, `kinashi_tower` and `bravo_labs`.
See [location-music.md](../../music/docs/location-music.md) for the rules and how to add a track.

### Entering and leaving the stage

Bring a character on stage before they say a word, take them off when they walk out, and clear the stage when the
scene changes:

```ink
~ enter_stage("claire")
Claire is already at the counter when you come in.
CLAIRE: "I'll leave you to it."
~ exit_stage("claire")
Claire walks out, and the door clicks shut behind her.
~ clear_stage()
-> next_morning
```

- `enter_stage(character)` brings one character on stage, at the end of the row, without making them the speaker.
  Their sprite fades in. Someone on stage already stays where they are.
- `exit_stage(character)` takes one character off the stage. `clear_stage()` takes everyone off. Their sprites fade
  out, and the others spread out again once they are gone. Someone who is not on stage stays off it.
- **It takes effect with what the story shows next**: the next line, or the choices or end if no line comes first.
  Above, Claire fades in as *Claire is already at the counter…* appears, and out as *Claire walks out…* does. Several
  calls before one line apply in the order written, and before that line's speaker joins, so a character who leaves
  and speaks again in it stays on stage.
- **The first line after the map starts a new dialogue** with nobody on stage: everyone left it when the story
  handed over to the map. The same goes for the first line after a `CHAPTER` or `POWERSHIFT` screen. Calls just
  before it apply after that,
  so `enter_stage` there brings the character into the new dialogue. Calls just before conversations and missions wait
  for the next line after the map.
- **Speaking brings a character back** too, at the end of the row, as the first time.
- An id no character has, such as `exit_stage("clare")`, stops the story, like every other function.
- In Inky all three do nothing.

### Testing a story in the game

You don't need to add the story to the project to try it:

1. In inky, **File > Export to JSON**, and save the `.ink.json` anywhere.
2. Run the game and press **Import ink JSON…** in the start menu, then pick the file.
3. A progress bar shows while the story loads. The game then opens the city map, which plays your story in place
   of its default story (`story.ink.json`), with every function the game offers.

If the file is not a story the game can play, for example because it is not an ink export or it is broken, a
message at the bottom of the screen says why and the menu stays open. The game keeps the story until you import
another one, or until it is closed. To test a new export, go back to the start menu and import it again. A story
you import is called `import:<file name>` in the log and in telemetry.

To get through a story quickly, hold Space or Enter to fast-forward. In the editor's runs, press **Tab** to skip
to the next conversation or mission on the map, picking the first of every choice on the way. Press **Tab** again in a
drive to arrive at once ([dialog-view.md](../../dialog/docs/dialog-view.md#debug-skip)).

The city map's default story is `content/stories/story/story.ink`; its compiled export is `story.json`.
Re-export it from Inky after changing the source. The root includes four chapter folders: `the_cover_up`,
`the_promise`, `the_price` and `the_betrayal`. Each opens with its numbered `CHAPTER` title screen and returns to the
Garage before the next chapter. Only chapter four ends the campaign. The campaign contains no power variables or
`POWERSHIFT` lines.

Every visit is a conversation selected on the map. Every delivery is a mission with an explicit start, destination,
description and deadline. In chapter one the courier picks whose delivery to take before driving to Yamamoto; its
`delivery` list carries that pick through the hospital and report. Later chapters keep jobs from clients already
visited available while offering conversations with those not yet visited. Visit flags begin false and change when
the visit runs, including the Shepard's chapter-one visit that changes his chapter-two greeting.
In chapter four, every job collects the archive at the Civic Registrar (`registrar`), drops Linda off at the Power
Substation, delivers the archive and ends on a timed drive home. Two variables carry earlier outcomes forward:
`tobias_dead` (chapter one's delivery) and `heiress_has_module` (whether the Heiress got her father's module in chapter
three).

`CoverUpStoryTests` checks chapter-one deliveries. `CampaignStoryTests` plays complete routes against the actual
world integrations, including mission save/resume and all four chapter transitions. `barks.ink` is the writers'
reference: it is included, but nothing diverts to it, so it never plays or appears in the default VA sheets.

The root folder also holds `functions.ink`, `variables.ink` and the standalone `syntax.ink` reference. INCLUDE paths
in every chapter are relative to this root, including includes inside the chapter folders.

## Line formats

Most lines are shown in the dialog. A few are screens of their own, shown instead of it, and must stand on a line of
their own ([chapters.md](../../chapters/docs/chapters.md)):

| Format | Shown as |
| --- | --- |
| `CHAPTER <NUMBER>: <TITLE>` | The chapter screen: `CHAPTER <NUMBER>`, then the title under it. Power tracking is optional and disabled for the canonical campaign. |
| `POWERSHIFT` | The power shift screen: each character's power, filling from the chapter's start to now. |
| Anything else | A line in the dialog (see [Speakers](#speakers)). |

The story waits for the screen's animation before it goes on, and the choices after the line are offered only then.
A line that starts like one but does not follow the format is logged as an error and shown as written.

## Choice formats

The text of a choice can say how the game offers it. The dialog reads each choice with the choice parsers:

| Format | Offered as | Parser |
| --- | --- | --- |
| `CONVERSATION: <location_id> <description>` | A speech bubble over the location on the city map, with the description as its tooltip. Picking it takes the player there, then picks the choice ([conversations.md](../../conversations/docs/conversations.md)). | `ConversationChoiceParser` (conversations) |
| `MISSION: <start_location_id> <destination_location_id> <description> [name:value …]` | An exclamation mark over the start on the city map, with the description as its tooltip. Picking it drives the journey to the destination, then the story goes on from the choice with the player there ([missions.md](../../missions/docs/missions.md)). It takes arguments, such as `time:1000`. | `MissionChoiceParser` (missions) |
| Anything else | A button in the dialog. | `TextChoiceParser` (story), the fallback |

- The text is trimmed first, the space after the colon is optional, and `CONVERSATION` and `MISSION` must be in
  capitals. `ChoiceText` (story) reads both.
- **The description is required.** It is everything after the ids, up to any arguments, as written. It may hold
  spaces, but not end in a word with a colon, as that word reads as an argument.
- **All or nothing.** If any choice in a list is a conversation or a mission, every choice in it must be one of them;
  the two may be mixed, and a location may offer several. A choice that is not, or that names a location the world
  does not hold, is logged as an error and not offered.
- **Arguments.** A format may take optional arguments after the description, written `name:value` and separated by
  spaces, in any order: `MISSION: garage high_garden Deliver it time:1000`. `ChoiceArguments` (story) reads them for
  every format. Names are in lower case and case sensitive, and neither name nor value may be empty or hold spaces.
  An argument the format does not take, one given twice, or a value the format cannot read makes the choice
  **malformed** (`MalformedChoice`): it is logged as an error with the reason and not offered, never shown as a
  button. So is a choice without a description, or a mission that starts where it ends. A location id cannot hold a
  space.
- **Bracket the text** (`+ [CONVERSATION: high_garden Meet the Treasurer]`), or ink prints it as the next line.
- **The game moves the player.** Picking a conversation moves the player character to its location before the story
  goes on; a mission moves them to its destination once the drive is over. Do not move the player character to arrive
  yourself.

```ink
=== garage ===
Who calls?
+ [CONVERSATION: high_garden Meet the Treasurer] -> high_garden
+ [CONVERSATION: kinashi_tower Talk to the Heiress] -> kinashi_tower
+ [MISSION: kinashi_tower power_substation Deliver the drive time:120] -> substation
```

The map shows only the locations with options, and where the player is, and fades every other location to its dot.

`content/stories/story/story.ink`, the story the city map plays, offers its private visits and deliveries this
way.

### Adding a format

A format is an `IChoiceParser` (`story/models/`): `IChoice? Parse(string text)` gives what the text means, or `null`
when the text is not in its format. Put it, and the `IChoice` record it returns, in the `models/` folder of the
feature that offers the choice. Add it to `DialogChoices.Parser` (`dialog/models/`), a `MasterChoiceParser` that
asks its parsers in order and gives the first answer. Keep `TextChoiceParser` last: it reads any text, so no
parser after it is ever asked.

## How a story runs

```
WorldStateNode (main scene)                     StoryNode (story scene)          …StoryNode integrations
        │  ◄── WorldStateRequestedEvent ──────────── OnBusSetup
        │  ─── WorldStateChangedEvent(rev 0) ──────► loads the .ink.json
        │                                            ── StoryLoadedEvent(runtime) ──► each binds its functions
        │                                            ◄─ StoryIntegrationRegisteredEvent ─┘
        │                                            nothing missing → reads the first line
        │  ◄── WorldChangeRequestedEvent(story#2) ── a read changed the world
        │  ─── WorldStateChangedEvent(rev 1, story#2)► publishes the line
                                                     ── StoryLineEvent / StoryChoicesEvent / StoryEndedEvent ──► UI
                                                     ◄─ StoryContinueRequestedEvent / StoryChoiceSelectedEvent ── UI
```

### One read is one transaction

Every time the story reads a line (one ink `Continue`), it opens a **transaction**: a copy of the latest world.
Every function the story calls during that read reads and changes the transaction, so a call sees the changes
made earlier in the same read, by any feature. When the read is done, its changes are committed together:

1. The story node publishes a `WorldChangeRequestedEvent`. It carries the changed instances (e.g. the hero with
   their new inventory), how many slots time moved, the revision the read started from, and the calls that made
   the changes. The calls
   are recorded in telemetry.
2. The `WorldStateNode` merges the changed instances into the latest world, moves its time by the same number of
   slots, raises the revision, and answers
   with a `WorldStateChangedEvent` that carries the same request id. Every consumer that reads the world updates
   from it.
3. Only then does the story node publish the line. The next read starts from the world that holds this read's
   changes.

Functions that change the world are bound so ink never runs them while it looks ahead to the next line. A change
therefore happens exactly once, in the read that shows the text after it.

### The weakness: several sources of change, no locking

The world is merged per instance, so changes to different characters or locations never overwrite each other.
Time moves by a slot count rather than being set, so advances from several sources add up.
When schedules are on, a move holds only while the world's time is the one it was made at. If another source moves
time on before a read's move is committed, the move has already ended once it is merged.
Nothing is locked, though. If something else changed an instance after the read's base revision, for example
another story running at the same time, the read's change still wins and the other change to that instance is
lost. The world-state node then publishes a `WorldChangeConflictEvent` naming the instances, and pushes a
warning, so the collision can be proven from telemetry rather than guessed.

### Turns

Every line, choice list and ending carries a **turn**. A UI answers with the turn it was shown:

- `StoryLineEvent(StoryId, Turn, Text, Tags, CanContinue)`: when `CanContinue` is set, answer with
  `StoryContinueRequestedEvent(StoryId, Turn)`. Otherwise a `StoryChoicesEvent` or `StoryEndedEvent` for the same
  turn follows.
- `StoryChoicesEvent(StoryId, Turn, Choices)`: answer with `StoryChoiceSelectedEvent(StoryId, Turn, Index)`.
- `StoryEndedEvent(StoryId, Turn)`: nothing more to read.
- `StoryFailedEvent(StoryId, Turn, Reason)`: the story stopped. It could not load, a read failed, or the world
  rejected a read's changes (`WorldChangeRejectedEvent`).

A request for any other turn is ignored, so a late or repeated click cannot skip a line. Reads that only run
logic and produce no text are not published; the story reads on by itself.

## The story service and imported stories

`StoryServiceNode` (`src/story/nodes/`) answers story queries and runs story operations that must outlive a scene.
It is an autoload, `StoryService` in the project settings, so it sits beside the main scene, and the event bus,
which registers the whole tree, finds it without wiring. Today it imports the stories writers test:

```
Start menu (StoryImportNode)           StoryService (autoload)                City map (StoryNode, PlaysImportedStory)
  ── StoryImportRequestedEvent(id, path) ──►  reads and checks the file
                                              on the thread pool
  ◄── StoryImportedEvent(id, storyId) ─────   keeps the ImportedStory
  ── SceneChangeRequestedEvent(city map) ─────────────────────────────────►  OnBusSetup
                                              ◄── StorySourceRequestedEvent(id) ──
                                              ── StorySourceAnsweredEvent(id, story) ──►  loads it once the world is in
```

- **Import.** `StoryImportRequestedEvent(RequestId, Path)` takes an absolute path, or a `res://` or `user://` one.
  The service reads the file and checks it with `StoryImporter` (`models/`) off the main thread, so the UI keeps
  running, and answers with exactly one `StoryImportedEvent(RequestId, StoryId)` or
  `StoryImportFailedEvent(RequestId, Path, Reason)`. A successful import replaces the story it held. If a second
  import is asked for before the first is done, the first fails as superseded, so only the latest can replace it.
- **Source.** `StorySourceRequestedEvent(RequestId)` is answered with
  `StorySourceAnsweredEvent(RequestId, Story, Suspended)`: the `ImportedStory` it holds, or `null`, and the
  suspended story, if any (see [Suspending and resuming](#suspending-and-resuming)). Telemetry writes only the
  stories' ids.
- **Who plays it.** Every `StoryNode` asks, and loads once it has both the world and the answer, in either order.
  One with **Plays Imported Story** set plays the import in place of its **Story Path**, or its **Story Path** when
  nothing was imported. A node with the setting off plays its own story, as before. The imported story's id,
  `import:<file name>`, is the story id on every event it plays.

The start menu's side is described in [start-menu.md](../../menu/docs/start-menu.md).

### Suspending and resuming

A story can go on in another scene, such as when a mission drives to its destination
([missions.md](../../missions/docs/missions.md)): the scene that plays it is freed, and the story picks up where it
was once a scene plays it again. The story node hands its state to the service, which outlives every scene:

```
requester                          StoryNode                             StoryService (autoload)
  ── StorySuspendRequestedEvent(id, story, turn, index) ──►  makes the choice, saves ink's state, reads no more
                                     ── StorySuspendedEvent(id, SuspendedStory) ──►  holds it
  ◄──────────────────────────────────────────────── StorySuspensionStoredEvent(id) ──
  the scene may go now
…
whoever knows the outcome ── StoryVariablesSetRequestedEvent(id, values) ──►  sets them on the held story
                                   ◄── StoryVariablesSetEvent(id, story) / StoryVariablesSetRejectedEvent(id, reason) ──
next scene's StoryNode ── StorySourceRequestedEvent ──►  ◄── StorySourceAnsweredEvent(…, Suspended) ── hands it out once,
                                                               once it awaits nothing
  loads the story, restores the state, sets the variables, binds, reads on from the choice made
```

- **Only choices suspend.** The request names the turn of the choices on show and the choice to make, just like a
  `StoryChoiceSelectedEvent`. The node playing that story answers with exactly one `StorySuspendedEvent` or
  `StorySuspendRejectedEvent(RequestId, StoryId, Reason)` (another turn, a line rather than choices, or a choice
  not offered); a rejected story is as it was.
- **The requester waits for the service.** Only `StorySuspensionStoredEvent` with the same request id says the story
  is safe, so the requester frees the scene only then.
- **The service hands it out once.** It goes with the next source answer, and the service drops it. A node that
  plays another story drops it too, with a warning. A `StorySuspensionDropRequestedEvent`, such as for a new game,
  drops it as well, answered with one `StorySuspensionDroppedEvent`; the save game hands its story to the service
  with a `StorySuspendedEvent`, as a story node does ([save-game.md](../../savegame/docs/save-game.md)).
- **Awaited variables.** The request may name variables the story waits for (`Awaiting`), such as a mission's
  outcome. A `StoryVariablesSetRequestedEvent` sets them on the held story; the service answers it with exactly one
  `StoryVariablesSetEvent` or `StoryVariablesSetRejectedEvent` (no story held, or a name the story does not await).
  Until the story awaits nothing, every `StorySourceRequestedEvent` waits, and it is answered the moment the last
  value is set. So it does not matter whether the values or the next scene's request come first. The rules are
  `SuspensionHold`'s (`models/`, tested); the service only publishes its answers.
- **What is kept.** `SuspendedStory(Id, Turn, State)`, with the variables it awaits and those set on it: ink's own state (`StoryRuntime.SaveState`, every variable,
  visit count and where the story is) and the turn, so the turns go on from it. The world is not part of it: it
  lives in the main scene's `WorldStateNode` and stays as it was. The variables set on it are set after the state is restored (`StoryRuntime.SetVariable`), over their saved
  values. The functions are bound afresh, as for any load.
  Telemetry writes only the id.

### Snapshots

A `StorySnapshotRequestedEvent(RequestId, StoryId, Turn)` asks the node playing a story for its state while it offers
the choices of that turn, without choosing: the save game takes one at every map hub. The node answers exactly once,
with `StorySnapshotTakenEvent(RequestId, SuspendedStory, World, Revision)` (ink's state, the turn and the world it
holds) or `StorySnapshotRejectedEvent(RequestId, StoryId, Reason)` if it does not offer that turn (it moved on, or the
turn is a line). The story goes on as it was. A node restored from a snapshot, like a suspended story, offers the same
choices at the same turn. Telemetry writes only the ids, the turn and the revision.

## Scenes

### `scenes/main.tscn`

| Node | Script | Settings |
| --- | --- | --- |
| `WorldState` | `src/world/nodes/WorldStateNode.cs` | **World**: the game's `GameWorldResource`. Without one the world starts empty. |

It sits in the main scene so the world outlives every scene switch. No connections are needed; the bus finds it.

The story service is not in the main scene: it is the `StoryService` autoload
(`res://src/story/nodes/StoryServiceNode.cs`, **Project > Project Settings > Globals > Autoload**). The bus finds it
there too.

### `scenes/story.tscn`

| Node | Script | Settings |
| --- | --- | --- |
| `StoryScene` (`Node`) | | |
| `Story` | `src/story/nodes/StoryNode.cs` | **Story Path**: the `.ink.json` to play. **Plays Imported Story**: plays a story a writer imported from the start menu in place of **Story Path** (on the city map). |
| `ItemStory` | `src/items/nodes/ItemStoryNode.cs` | |
| `CharacterStory` | `src/characters/nodes/CharacterStoryNode.cs` | **Day**: the game's `DayConfigurationResource`. |
| `LocationStory` | `src/locations/nodes/LocationStoryNode.cs` | |
| `TimeStory` | `src/time/nodes/TimeStoryNode.cs` | |
| `ClockStory` | `src/time/nodes/ClockStoryNode.cs` | **Day**: the game's `DayConfigurationResource`. |
| `StageStory` | `src/dialog/nodes/StageStoryNode.cs` | |

The world counts time without knowing the day, so the nodes that turn time into a slot are given the day. Assign
the same `DayConfigurationResource` as the `GameWorldResource`'s **Day**. Without one they push a warning, and
stories that ask about now fail.

No connections are needed. Add a UI that consumes the line, choice and ending events and publishes the
continue and choice events, such as the [dialog view](../../dialog/docs/dialog-view.md). The integration nodes can be left out of a scene whose stories never call that
feature, but a story waits until every function it calls is bound.

## For code: adding a feature's functions

1. In the feature's `models/`, write an `IStoryIntegration` with a `Name` and a `Register(StoryRuntime runtime)`
   that binds the functions:
   - `runtime.Query<T1, …, TResult>(name, (world, a, …) => …)` reads the read's `GameWorld`. Ink may call it while
     looking ahead, so it must not change anything.
   - `runtime.Change<T1, …>(name, (transaction, a, …) => transaction.Set(changed))` changes the read's
     `WorldTransaction` and returns it (`transaction.AdvanceTime(n)` moves time). Ink never calls it while looking
     ahead, and every call is recorded.

   - `runtime.Direct<T1>(name, (world, a) => direction)` gives an `IStoryDirection`: something for whoever shows the
     story, such as a character leaving the stage, that changes nothing in the world. It reads the read's
     `GameWorld`, to check its arguments. Ink never calls it while looking ahead. The `StoryNode` publishes the
     directions of every read since it last showed something as one `StoryDirectionsEvent`, just before the next
     line, choices or end. The feature that shows them defines the direction records, in its `models/` folder, and
     its node reads them from that event (see `StageStoryIntegration`, `dialog/models/`).

   Reuse the feature's world extensions, throw for an unknown id, and test the functions against a compiled story
   (`tests/InteractiveFiction.Domain.Tests/support/StoryCompiler.cs`).
2. In the feature's `nodes/`, derive a node from `StoryIntegrationNode` that returns the integration from
   `CreateIntegration()`.
3. Add that node beside the `StoryNode` in the story scene, and declare each function in
   `content/stories/story/functions.ink` (and its copies) with a comment before it that says what it does. Also give it a fallback for
   Inky, with the same name and parameters, in the file's fallbacks section; a test checks that every function has one.

Ink passes ints, floats, strings and bools. A function takes up to four arguments, a query up to three
besides the world, and a direction up to one.
