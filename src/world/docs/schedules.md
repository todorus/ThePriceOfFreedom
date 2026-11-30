# Time slots, locations, characters and schedules

Every day is divided into named time slots. Each character is at one location, or nowhere. By default stories move
characters; a gameplay setting lets characters follow the same schedule every day instead.
Designers set this up with resources; writers refer to everything by **id**, and the game displays the **name**.

## Resources

| Resource | Holds | Feature |
| --- | --- | --- |
| `DaySlotResource` | `Id`, `Name` of one time slot | `src/time/` |
| `DayConfigurationResource` | `Slots`: the day's slots, in order | `src/time/` |
| `LocationResource` | `Id`, `Name` of one location | `src/locations/` |
| `LocationRegistryResource` | `Locations`: the world's locations, also the ones the city map places | `src/locations/` |
| `CharacterResource` | `Id`, `Name`, `StartLocation`, `Schedule`: one location per slot | `src/characters/` |
| `CharacterRegistryResource` | `Characters`: world membership and sprite lookup | `src/characters/` |
| `GameplaySettingsResource` | `CharactersFollowSchedules` | `src/gameplay/` |
| `GameWorldResource` | `Gameplay`, `Day`, `LocationRegistry`, `CharacterRegistry`, `PlayerCharacter`, `ItemTypes` | `src/world/` |

Every new resource gets a random GUID as its id. Replace it with a short, stable id that writers can type,
such as `morning`, `tavern` or `innkeeper`. An id must be unique among the slots, locations or characters.

## Setting up a world

1. Create a `DaySlotResource` for each part of the day, for example `morning` / "Morning", `afternoon` / "Afternoon"
   and `evening` / "Evening".
2. Create a `DayConfigurationResource` and add the slots to `Slots`, in the order they happen. The number of
   slots in a day is the length of this list.
3. Create a `LocationResource` for each place, and add it to a `LocationRegistryResource` (manually or with
   **Collect location resources**; see [location-registry.md](../../locations/docs/location-registry.md)).
4. Create a `CharacterResource` for each character. Set `StartLocation` to where they are when the game starts,
   or leave it empty for nowhere. If characters follow schedules, fill `Schedule` instead: one location per slot,
   in the same order as the day configuration: entry 0 is the first slot, entry 1 the second, and so on.
5. Optionally, create a `GameplaySettingsResource` and tick `CharactersFollowSchedules` to make characters follow
   their schedules (see below).
6. Add the character resources to a `CharacterRegistryResource`. Create a `GameWorldResource` and assign the
   gameplay settings, day configuration, the location registry to `LocationRegistry` and the character registry
   to `CharacterRegistry`. Item types and
   starting inventories are described in [inventories.md](../../items/docs/inventories.md).
7. Set `PlayerCharacter` to the character the player plays, an entry in the assigned registry. The player starts
   where that character starts, and is wherever that character is: the city map routes from there.

The existing world and city map share `content/characters/character_registry.tres`. To add a character, create
and configure its resource, then add it to that registry (manually or with **Collect character resources**).
No second character list needs updating. An unassigned registry supplies no characters. Null entries are skipped;
when ids repeat, the first entry is used. Initialization converts the entries to immutable runtime characters;
story movement changes runtime state without editing the authored resources. Registry changes apply to newly
initialized worlds.

## Where characters are

`GameplaySettingsResource.CharactersFollowSchedules` decides how the game places characters. Without a
`GameplaySettingsResource` on the `GameWorldResource`, it is off.

| Setting | Where a character is | What `move_character` does |
| --- | --- | --- |
| Off (default) | At their `StartLocation`, until a story moves them. `Schedule` is ignored. | Moves them for good, until another story moves them. |
| On | Where their `Schedule` puts them in the current slot. `StartLocation` is ignored. | Moves them for the rest of the current slot; when time moves on, they are back on their schedule. |

Several characters can be at the same location at once.

## How a schedule is read

Only when characters follow schedules. Day: `morning`, `afternoon`, `evening`.

| Schedule | Morning | Afternoon | Evening |
| --- | --- | --- | --- |
| `[forge, forge, tavern]` | forge | forge | tavern |
| `[tavern]` | tavern | tavern ¹ | tavern ¹ |
| `[home, <empty>, home]` | home | nowhere | home |
| `[gate, gate, gate, barracks]` | gate | gate | gate ² |

- **Staying for several slots:** repeat the location, as the forge is repeated in the first row.
- **Several characters at one location:** schedule them at the same location in the same slot. They are all there.
- ¹ **A schedule shorter than the day** keeps its last location for the remaining slots, and you get a warning.
- **An empty entry** means the character is nowhere during that slot, and you get a warning in case it was not
  intended. Use it on purpose for a character who is away.
- ² **A schedule longer than the day** never uses its extra entries, and you get a warning.

## Warnings

`GameWorldResource.Validate()` reports configuration mistakes. None of them stop the game. They are shown:

- in the editor, on a `WorldValidatorNode`, as the warning triangle in the scene tree (see below);
- at runtime, as debugger warnings when `GameWorldResource.ToGameWorld()` builds the world.

| Warning | Meaning |
| --- | --- |
| `NoDaySlots` | The day configuration has no slots, so time has no slot and nobody follows a schedule. |
| `DuplicateId` | Two slots, locations, characters or item types share an id. Only the first is used. |
| `NoStartLocation` | Schedules off: a character has no start location, so they are nowhere until a story moves them. |
| `UnknownStartLocation` | A character starts at a location that isn't in the world's `LocationRegistry`. |
| `NoPlayerCharacter` | The world has no `PlayerCharacter`, so the game does not know where the player is. |
| `UnknownPlayerCharacter` | The `PlayerCharacter` is not an entry in the world's `CharacterRegistry`. |
| `EmptySchedule` | Schedules on: a character has no schedule, so they are never anywhere. The schedule warnings below are only given when schedules are on. |
| `ScheduleTooShort` | Fewer entries than slots. The last entry fills the remaining slots. |
| `ScheduleTooLong` | More entries than slots. The extra entries are never used. |
| `UnassignedScheduleEntry` | An entry is empty. The character is nowhere during that slot. |
| `UnknownLocation` | A character is scheduled at a location that isn't in the world's `LocationRegistry`. |
| `UnknownItemType`, `UnassignedInventoryEntry`, `AmbiguousInventoryHolder` | Inventory mistakes; see [inventories.md](../../items/docs/inventories.md#warnings). |

### Hookup: showing warnings in the editor

The validator is a plain node with no runtime behaviour, so it can live in any scene the designer works in,
or in a scratch scene of its own:

1. Add a child `Node` named `WorldValidator`, and attach `src/world/nodes/WorldValidatorNode.cs`.
2. Assign the `GameWorldResource` to its `World` property.

The node watches every resource in the world, including the registry and its nested character resources.
Replacing the registry, editing its entries, or editing a character's start location, schedule or inventory
refreshes subscriptions and updates the warning triangle right away.

## For writers and code

`GameWorld` (`src/world/models/`) holds every slot, location, character and item type, by id:

- `Get<Character>("innkeeper")`, `Get<Location>("tavern")`, `Get<DaySlot>("morning")`: look up an instance and its
  display `Name`.
- `Contains<T>(id)`: whether the id exists. `GetAll<T>()`: every instance, in configuration order.

The gameplay feature adds `Gameplay()`, the game's `GameplaySettings` (`GameplayWorldExtensions`, `src/gameplay/models/`).
Without settings in the world, it is `GameplaySettings.Default`, in which characters do not follow schedules.

The characters feature adds the location queries (`CharacterWorldExtensions`, `src/characters/models/`). Both follow
the gameplay settings, and leave out a story's move that holds only for the current slot:

- `LocationOf(characterId, slotId)`: where a character is during the slot, or `null` if nowhere.
- `CharactersAt(locationId, slotId)`: everyone at a location during the slot, in configuration order.

It also answers where a character is now and who the player is:

- `LocationNow(characterId)`: where a character is at the world's current time, including a story's move in the
  current slot, or `null` if nowhere.
- `PlayerCharacter()`: the `Character` the player plays, or `null` when the world names none. The world holds which
  one as a `Player` (under the id `player`), built from `GameWorldResource.PlayerCharacter`.

A `Character` holds both: `Location` is where the designer or a story put them, with `MovedAt`, the time of a story's
move; `Schedule` is their day. `Character.LocationNow(now, slotIndex, followSchedules)` combines them.

The time feature adds `Day()`, the day's slots in order (`TimeWorldExtensions`, `src/time/models/`).

The world also keeps the current time, `GameWorld.Now`: a count of slots starting at 0. `DayConfiguration.SlotAt(now)`
is the slot it is now (the count modulo the slots of the day), and `DayAt(now)` is the day, counting from 0.

Stories read where characters are, names and the time through `character_name`, `location_of`, `location_of_at_time`,
`is_at`, `is_at_time`, `location_name`, `slot_name`, `current_slot` and `current_day`, move characters with
`move_character` and move time with `advance_time` (see
[functions.ink](../../../content/stories/story/functions.ink)).

**An unknown id throws** `UnknownWorldIdException`, naming the type and the id, so a typo in a script fails
loudly instead of finding nothing. Check with `Contains<T>(id)` first when an id may legitimately be missing.
