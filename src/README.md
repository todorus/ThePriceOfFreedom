# Source

Each feature of the game is a folder under `src/<feature>/`, laid out as described in
[architecture.md](../docs/architecture.md#domain-folder-structure-mandatory):

```
<feature>/
├── authoring/   ← Resource classes for editor configuration
├── commands/    ← ICommand implementations
├── events/      ← IDomainEvent records carried by the event bus
├── dto/         ← GodotObject wrappers for intra-scene data carriers
├── docs/        ← Markdown documentation for this feature
├── nodes/       ← Adapter nodes that connect domain to presentation
└── models/      ← Runtime domain models (pure C#, compiled into InteractiveFiction.Domain)
```

`src/` holds only the game. `models/` folders compile into `InteractiveFiction.Domain`, which may use the pure half
of blipsblops but not Godot; everything else compiles into the game. The shared library the game is built on
lives in `addons/blipsblops/` and `addons/blipsblops_art_pipeline/` (see
[Project structure](../docs/architecture.md#project-structure-mandatory)).

| Feature | Contents |
| --- | --- |
| `time/` | The day configuration: its ordered, named time slots. |
| `locations/` | The locations the player can visit, the marker that shows one on the city map, and the conversations and missions offered there as map options: their icons over the marker and the list beside the map ([city-map-game.md](roads/docs/city-map-game.md)). |
| `roads/` | The city's road network and where the locations lie on it, laid out with the city map editor in the 3D editor ([city-map-editor.md](roads/docs/city-map-editor.md)), and the city map the player sees, with the journey of the option the player points at ([city-map-game.md](roads/docs/city-map-game.md)). |
| `buildings/` | The city's holographic buildings, generated inside the city limits and clear of the roads, and drawn as see-through blocks with glowing edges ([buildings.md](buildings/docs/buildings.md)). |
| `conversations/` | Conversations the player goes to: the `CONVERSATION: <location_id> <description>` choice, offered on the city map, and the node that moves the player there before the story goes on ([conversations.md](conversations/docs/conversations.md)). |
| `missions/` | Journeys the player drives: the `MISSION: <start> <destination> <description>` choice, offered on the city map at its start, and the nodes that suspend the story, drive the journey, move the player to the destination and come back to the map, where the story goes on ([missions.md](missions/docs/missions.md)). |
| `driving/` | The drive between two locations: a weaving highway generated around a spine, lane traffic at a constant speed per lane, the player's bike and the high side camera, for now as its own scene ([driving.md](driving/docs/driving.md)). |
| `trailer/` | Trailer shots: a scene that stages the bike frozen in traffic with its light trail and lean, from the game's own parts, and captures stills and camera moves to PNG ([shots.md](trailer/docs/shots.md)). |
| `characters/` | The characters, where they start, their daily schedules, who is where, and which one the player plays; stories move them. |
| `gameplay/` | The gameplay settings the designer chooses for the whole game, such as whether characters follow schedules. |
| `items/` | Item types, quantities and the inventories of characters and locations ([inventories.md](items/docs/inventories.md)). |
| `story/` | Ink stories: the runtime features bind their functions to, the story node that plays a story against the world one transaction per read, and its playback events, the choice parsers that read what a choice's text means, and the story service, an autoload that imports the stories writers test ([ink-integration.md](story/docs/ink-integration.md)). Each feature's own functions live in that feature. |
| `credits/` | The credits the story ends on: who worked on the game, authored in `content/credits/credits.tres`, and the screen that fades in with the credits' track when the player presses The End, shows the title and then a page per person, with their image and audio, and goes back to the start menu ([credits.md](credits/docs/credits.md)). |
| `controls/` | Playing without a mouse: the input map's bindings, the autoload that moves the focus through menus and dialogs with the keys, the stick and the D-pad, the autoload that tells whether the player uses the keyboard and mouse or a controller, and the input instructions that show for that scheme ([controls.md](controls/docs/controls.md)). |
| `menu/` | The start menu, with its story import: the file dialog, the loading overlay and the toast that reports a failed import ([start-menu.md](menu/docs/start-menu.md)), and the pause menu of the story and the drive ([pause-menu.md](menu/docs/pause-menu.md)). |
| `audio/` | The audio buses the music, the voices and the engine play on, and the autoload that sets their volumes from the options ([audio.md](audio/docs/audio.md)). |
| `music/` | The music: the `Music` autoload that plays clips on named channels and crossfades them, the cue a scene's theme is asked for with ([music.md](music/docs/music.md)), and the location tracks the story's `#bgm_` tags ask for ([location-music.md](music/docs/location-music.md)). |
| `savegame/` | The one save game: ink's state and what each feature keeps of the world, saved at every map hub to the player's data folder by the `SaveGame` autoload, and the start menu's Continue and New game ([save-game.md](savegame/docs/save-game.md)). |
| `options/` | The game options the player chooses, such as how fast the story's text appears and how loud the sound plays: their defaults, the `GameOptions` autoload that owns them, the player's options file, and the options screen ([options.md](options/docs/options.md)). |
| `world/` | `GameWorld`, the store of every instance of every type, `GameWorldResource`, which builds it and validates the configuration, and `WorldStateNode`, which owns the latest world at runtime ([architecture](../docs/architecture.md#the-game-world-mandatory), [schedules.md](world/docs/schedules.md)). |
