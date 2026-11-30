# Save game

The game keeps **one** save game, so the player can stop and go on later. It is a file in the player's data folder
(`user://save.json`, beside `user://options.cfg`), so the player never sees a file dialog or a permission prompt.

The start menu offers it with two buttons ([start-menu.md](../../menu/docs/start-menu.md#continue-and-new-game)):

- **Continue** goes on from the save game. It is greyed out while there is none.
- **New game** starts the story from the top. With a save game, it first asks the player to confirm, since the new
  game replaces it.

A debug build also has **Clear save** under the dev tools, which deletes the save game.

## What is saved, and when

The save is taken **at the map hubs**: every time the story offers its conversations and missions on the city map
(`MapOptionsOfferedEvent`). It holds:

- **ink's state** (`StoryRuntime.SaveState`): every variable, visit count and where the story is, at the choices on
  show, and the turn;
- **what each feature keeps of the world** (`WorldSave`): where every character is, the player too, and when a story
  last moved them; every inventory; the time.

Nothing is saved while driving: a mission suspends the story before the drive, and the map offers nothing until the
story goes on after it. So Continue always lands on the map, at the last hub: before the drive if the player left
during it, or the next hub after it. Lines and dialog buttons are not save points, because ink cannot step back to show
the line before a choice again. The save is kept at the story's end, so Continue replays from the last hub.

Only the story the city map plays as its own is saved. A story a writer imported from the start menu (`import:<file>`)
never is.

## How it works

| Part | Where |
| --- | --- |
| The owner | `SaveGameNode` (`nodes/`), the `SaveGame` autoload: `scenes/save_game.tscn` |
| The file | `SaveGameFormat` (`models/`, pure, tested) |
| The world's sections | `IWorldSaveIntegration` (`world/models/`), one per feature: `CharacterSaveIntegration` (`characters/`), `ItemSaveIntegration` (`items/`), `TimeSaveIntegration` (`time/`), listed by `WorldSave.All` (`models/`) |
| Continue and new game | `SaveGameOperation` (`models/`, pure, tested) |
| The buttons | `ContinueButtonNode`, `NewGameButtonNode`, `ClearSaveButtonNode` (`menu/nodes/`) |
| The events | `events/`, and the story's `StorySnapshot…`, `StorySuspensionDrop…` and the world's `WorldResetRequestedEvent` |

### Saving

```
DialogNode ── MapOptionsOfferedEvent(story, turn) ──► SaveGame
SaveGame ── StorySnapshotRequestedEvent(id, story, turn) ──► StoryNode: still offering that turn?
StoryNode ── StorySnapshotTakenEvent(id, SuspendedStory, world) ──► SaveGame: writes save.json
          └─ StorySnapshotRejectedEvent(id, reason) ─────────────► SaveGame: keeps the save it had
SaveGame ── SaveGameSavedEvent / SaveGameSaveFailedEvent, SaveGameStatusEvent(true)
```

- **The story is not changed.** The snapshot makes no choice; the story node answers with its state and the world it
  holds, or rejects the request if it no longer offers that turn (the player already picked). It answers exactly once.
- **A save is never half written.** The file is written beside the save (`save.json.tmp`) and moved over it.

### Continue

```
ContinueButton ── SaveGameContinueRequestedEvent(id) ──► SaveGame: reads save.json
SaveGame ── WorldResetRequestedEvent(id#reset) ──► WorldState ── WorldStateChangedEvent(id#reset)
SaveGame: loads every section onto that world ── WorldChangeRequestedEvent(id#load) ──► WorldState ── WorldStateChangedEvent(id#load)
SaveGame ── StorySuspendedEvent(id#story, saved story) ──► StoryService ── StorySuspensionStoredEvent(id#story)
SaveGame ── SaveGameContinuedEvent(id) ──► ContinueButton ── SceneChangeRequestedEvent(city map)
city map's StoryNode: goes on from the suspended story, as after a mission, and offers the hub's choices again
```

- **The world is loaded onto the world as it starts.** Only what changes while playing is saved; names, schedules and
  everything else authored come from the game that loads it. Something a save names that the world no longer holds,
  such as a removed character, is skipped with a warning.
- **The world's revision keeps rising** across the reset, so every reader that keeps the newest world takes it.
- **The story service holds the saved story** as it holds a suspended one, in place of any it held, such as a mission
  the player left in the middle of its drive.

### New game and clearing

- **New game** (`SaveGameNewRequestedEvent`) deletes the save, resets the world (`id#reset`) and drops any suspended
  story (`StorySuspensionDropRequestedEvent`, `id#drop`), then answers `SaveGameNewStartedEvent`, and the button opens
  the city map.
- **Clear save** (`SaveGameClearRequestedEvent`) only deletes the save, answered with `SaveGameClearedEvent`.

Each request is answered with exactly one success or `SaveGameFailedEvent(id, reason)`, such as for a file that
cannot be read; the buttons show the reason in the menu's toast. One continue or new game runs at a time; a request
while one runs fails. Each step waits for the answer carrying its own request id (`SaveGameOperation.Awaits`), so a
late or foreign answer is ignored.

### The file

```json
{
  "version": 1,
  "story": { "id": "res://content/stories/story/story.json", "turn": 42, "state": "<ink's saved state>" },
  "world": {
    "characters": { "courier": { "location": "garage", "movedAt": null } },
    "items": { "courier": {}, "garage": {} },
    "time": { "now": 0 }
  }
}
```

It holds values only, so a file edited by hand cannot run code. A file of another version, or one that cannot be read,
is not continued: Continue says why. Ink's state is kept as the string ink wrote.

## Adding what a feature keeps

A feature that changes the world while playing adds an `IWorldSaveIntegration` in its `models/` folder, next to its
world extensions: a `Name` for its section, `Save(world)` writing only what changes, and `Load(transaction, section)`
putting it back onto the world as it starts, skipping (with a warning) whatever the world no longer holds. Add it to
`WorldSave.All` and test the round trip.

## Verification

`tests/godot/save-game-verification.tscn` plays the save game through the real main scene, the `SaveGame` autoload and
the start menu's buttons, saving to a file of its own ([tests/godot/README.md](../../../tests/godot/README.md#save-game-verification)):

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/save-game-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `SAVE GAME VERIFICATION PASSED`. The campaign verification also saves at every hub, to a file of its own.
