# Missions

A mission is a journey the player drives, from one location to another. The story offers it on the city map, at its
start. Once the player picks it, the driving scene opens. When the bike arrives, the player is at the mission's
destination, the game goes back to the city map, and the story goes on from the mission's choice.

## For writers

Write the choice as `MISSION: <start_location_id> <destination_location_id> <description>`, bracketed so ink does not
print it, optionally followed by arguments:

```ink
INCLUDE functions.ink
INCLUDE variables.ink

=== garage ===
Kimi has a package for High Garden.
+ [MISSION: garage high_garden Take Kimi's package time:240]
    {mission_deadline_met:
        The package is delivered, on time.
    - else:
        The package is delivered, but Kimi's buyer has gone.
    }
+ [CONVERSATION: bravo_labs Hear the Shepard out] -> bravo_labs
```

- It follows the rules of the [Choice formats](../../story/docs/ink-integration.md#choice-formats): the text is
  trimmed, the space after the colon is optional, `MISSION` must be in capitals, both locations must be ones the
  world holds, and the description is required. It is the icon's tooltip on the map, and the mission's line in the
  list beside the map when it is picked with the keys or a controller.
- The mission is offered **at its start**: its icon, an exclamation mark in a circle, stands over the start location,
  beside any other option there. Its journey, drawn while it is pointed at, goes from the start to the destination,
  wherever the player is. A mission that starts where it ends is malformed.
- Conversations and missions may be offered together. Plain choices may not be mixed in.
- **Arguments** come after the description, as `name:value`, separated by spaces, in any order
  ([Choice formats](../../story/docs/ink-integration.md#choice-formats)). A mission takes:

  | Argument | Meaning |
  | --- | --- |
  | `time:<seconds>` | A time limit, a number of seconds above 0 (`time:240`, `time:90.5`). The drive shows a countdown at the top of the screen. When it runs out the drive fails: it slows to a pause and offers Restart or Exit to main menu, and the story does not go on until a drive is completed in time ([driving.md](../../driving/docs/driving.md#how-it-works), *Race outcome*). |
  | `right:<true\|false>` | Whether the journey runs from left to right across the screen. Without it, or with `right:true`, it does; `right:false` drives it from right to left: the bike, the traffic, the forks, the junctions and the gantries run the other way, and the speedometer and the nav display swap corners ([driving.md](../../driving/docs/driving.md#how-it-works), *Direction*). |

  An argument a mission does not take, a typo (`tme:240`), one given twice, or a bad value (`time:0`, `time:soon`, `right:yes`)
  makes the choice malformed: it is logged as an error saying why and not offered.
- **The game moves the player** to the destination once the drive is over, before the story goes on. Do not move the
  player character yourself.
- For now every mission is the start menu's test drive: 3 km on `scenes/driving/driving.tscn`, with the mission's time
  limit and direction.
- The story goes on in the same place, with every variable as it was. The world is kept, as it lives in the main
  scene.

### The outcome

When the drive is completed, the game sets the story's `mission_deadline_met` before the story goes on from the
mission's choice. A drive is completed only when the bike arrives within the time limit, or the mission had none, so it
is `true`. A drive whose time runs out has failed (reaching the limit exactly is too late): it never finishes, so the
story is told nothing and stays suspended. The player restarts the drive, which drives the same mission again, or exits
to the start menu. Each mission sets it afresh, so it always tells the last mission's outcome.

Ink can only set a variable the story declares, so every story includes `variables.ink`, next to `functions.ink`
([Variables the game sets](../../story/docs/ink-integration.md#variables-the-game-sets)), which declares it
`false`. Inky reads that value, so try the late branch there; the game sets the real one.

Every story's `syntax.ink` has working examples of missions, with and without a time limit, and of reading the
outcome ([The syntax reference](../../story/docs/ink-integration.md#the-syntax-reference)).

### Trying it out

`content/stories/mission_test/` is a story to try missions with. Import its `story.ink.json` from the start menu
(**Import ink JSON…**), then open the city map. Its hub offers a test per button, each putting missions on the map,
all starting at the Garage:

| Test | On the map |
| --- | --- |
| Plenty of time | High Garden, 2 minutes |
| Tight | Kinashi Tower, 45 seconds: flat out, every fork right |
| Hopeless | Bravo Labs, 10 seconds: watch the countdown hold at `0:00.000` while the drive goes on |
| No time limit | Power Substation: no countdown, and the deadline is always met |
| Several limits on one map | Three missions with their own limits, written different ways, and a conversation at Bravo Labs |
| Mistakes | Six malformed missions, each logged as an error with its reason, and the one that is offered |

After each drive the story says whether you made it, as `mission_deadline_met` told it, and the hub keeps count.
A 3 km drive takes about 35 seconds flat out. In the editor's runs, press **Tab** in the drive to arrive at once (only
while time is left: once it runs out the drive has failed; see [driving.md](../../driving/docs/driving.md#debug-skip)), and Tab in the dialog
skips to the next missions on the map. A test checks the export matches the source, and that every test
offers what it says.

## How it works

| Part | Model (`models/`, pure, tested) | Node / event |
| --- | --- | --- |
| The format | `MissionChoice` (with its `TimeLimit`), `MissionChoiceParser`, reading arguments with `ChoiceArguments` and rejecting them as a `MalformedChoice` (`story/`) | — |
| The offer on the map | `DialogChoices`, `MapChoiceOption` (`dialog/`), `MapOption` (`locations/`) | `DialogNode`, `MapOptionsOfferedEvent` |
| The pick | `DialogSession.OnMapOptionChosen` gives the option picked | `MapOptionChosenEvent`, `MissionChosenEvent` |
| The mission | — | `MissionNode` |
| Suspending and resuming the story | `StoryRuntime.SaveState` / `RestoreState`, `SuspendedStory` (`story/`) | `StoryNode`, `StoryServiceNode` |
| The direction | `MissionChoice.Direction`, `TravelDirection` (`driving/`) | `DriveRequestedEvent.Direction`, `DrivingNode` (`driving/`) |
| The time limit | `Drive.TimeLimit`, `Countdown`, `CountdownReadout` (`driving/`) | `DriveRequestedEvent.TimeLimit`, `DriveClockNode` (`driving/`) |
| The outcome | `MissionOutcome`; `SuspensionHold` (`story/`) | `DriveFinishedEvent` (`driving/`), `MissionOutcomeNode`, `StoryVariablesSetRequestedEvent` |
| Arriving | `CharacterWorldExtensions.MovePlayer` (`characters/`) | `DriveRequestedEvent.Destination`, `MissionOutcomeNode`, `WorldChangeRequestedEvent` |
| The drive back | — | `DriveRequestedEvent.ReturnScene`, `ArrivalNode` (`driving/`) |

```
icon click / ui_accept ── MapOptionChosenEvent(turn, index) ──► DialogNode: a mission
DialogNode ── MissionChosenEvent(story, turn, index, mission) ──► MissionNode
MissionNode ── StorySuspendRequestedEvent(id, …, Awaiting: mission_deadline_met) ──► StoryNode: chooses, saves ink's state
StoryNode ── StorySuspendedEvent(id, story) ──► StoryService: holds it
StoryService ── StorySuspensionStoredEvent(id) ──► MissionNode
MissionNode ── SceneChangeRequestedEvent(driving, DriveRequestedEvent(3000, ReturnScene: city map, TimeLimit, Destination, Direction)) ──► switcher
MissionOutcomeNode: remembers the Destination from the DriveRequestedEvent the switcher publishes
… the drive: DriveClockNode counts down …
time runs out: DriveClockNode ── DriveTimeExpiredEvent ──► nothing goes on; DriveResultNode: FAILURE, Restart / Exit
               Restart: DriveResultNode ── SceneChangeRequestedEvent(driving, the same DriveRequestedEvent) ──► switcher
bike arrives in time: DriveClockNode ── DriveFinishedEvent(elapsed, limit, deadlineMet: true) ──► MissionOutcomeNode
MissionOutcomeNode ── WorldChangeRequestedEvent(move, player at Destination) ──► WorldState ── WorldStateChangedEvent(move)
MissionOutcomeNode ── StoryVariablesSetRequestedEvent(id, mission_deadline_met) ──► StoryService ── StoryVariablesSetEvent(id)
ArrivalNode ── SceneChangeRequestedEvent(city map) ──► switcher
city map's StoryNode ── StorySourceRequestedEvent ──► StoryService ── answer, with the suspended story,
                                                      once it awaits nothing
StoryNode: restores the state, sets mission_deadline_met, binds, reads the line after the mission's choice
```

- **The dialog does not make the choice.** For a mission, `DialogNode` publishes a `MissionChosenEvent` in place of a
  `StoryChoiceSelectedEvent`. The suspension makes the choice, so the story never reads on in a scene that is going.
- **The scene goes only once the story is safe.** `MissionNode` changes scene only on the
  `StorySuspensionStoredEvent` that answers its request. It ignores another mission while one is under way. A
  `StorySuspendRejectedEvent` drops the mission with an error, and the story stays as it was.
- **The player arrives before the story goes on.** `MissionOutcomeNode` asks the world's owner to move the player
  character to the destination, and sets the outcome only once the owner has answered that request (a rejection is
  logged as an error, and the outcome is set all the same). The service holds the story back until the outcome is
  set, so the story never reads the world before the player has arrived. A drive without a `Destination`, such as
  the start menu's, moves no one.
- **The outcome cannot be missed.** The story is suspended awaiting `mission_deadline_met`, and the service holds it
  back from the city map's request until `MissionOutcomeNode` has set it. Whichever comes first, the story goes on
  knowing the outcome. Only the arrival leaves the driving scene for the story, and the clock reports every arrival.
  A failed drive leaves it only for the same drive again (Restart) or the start menu (Exit to main menu).
- **Where to come back to** is the scene the mission set off from, which `MissionNode` learns from the
  `SceneChangedEvent` that announced it. Played on its own (F6) there is no bus, so no mission starts.
- **The drive** is the one the start menu's **Driving** button opens, plus the `ReturnScene`. Without one, as from
  the start menu, the arrival goes on to its `NextScene` as before.
- How a story is suspended and resumed is in
  [ink-integration.md](../../story/docs/ink-integration.md#suspending-and-resuming).

`tests/godot/mission-verification.tscn` plays a mission through the real main scene (see
[tests/godot/README.md](../../../tests/godot/README.md#mission-verification)).

## Hookup

`scenes/city_map.tscn` carries this already. For another scene that offers missions:

1. Under the scene's root, add a `Node` named `Mission`, and attach `src/missions/nodes/MissionNode.cs`.
2. Leave **Driving Scene** `res://scenes/driving/driving.tscn` and **Distance** 3000 m, or set the drive the missions take.

It is a bus participant, so it needs no connections. `scenes/driving/driving.tscn` carries the other half: a `Node` named
`MissionOutcome` with `src/missions/nodes/MissionOutcomeNode.cs`, which also needs no connections, beside the
`DriveClock` ([driving.md](../../driving/docs/driving.md#scene-hookup)). The scene also needs a `StoryNode` and a `DialogNode` that
offers options on a map ([dialog-view.md](../../dialog/docs/dialog-view.md#map-options)).
