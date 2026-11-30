# The Price of Freedom

The source code of *The Price of Freedom*, an entry to [GitHub Game Off 2026](https://itch.io/jam/game-off-2026)
(theme: SHIFT). It is an interactive fiction game, built with Godot 4.7 (.NET) on the blipsblops library.

## No assets

This repository holds the code only. The art, audio, voice lines, fonts, third-party asset packs and the story are
not included. The voice actors and artists asked that their work not be used to train AI models, and leaving it out
of this public repository respects that. Without them, the project does not build into the playable game.

## Layout

| Path | Contents |
| --- | --- |
| `scenes/` | The Godot scenes: the main scene (event bus and scene switcher), the start menu and the game scenes. |
| `src/<feature>/` | The game's own features, such as time, locations, characters, world, chapters, audio and buildings. |
| `addons/blipsblops/` | The blipsblops library: event bus, scene switching, telemetry, graphs, influence maps, Monte Carlo tree search, utilities. |
| `addons/blipsblops_art_pipeline/` | The art pipeline editor plugin. |
| `addons/city_map_editor/`, `addons/voice_lines/` | Editor plugins for the city map and the voice lines. |
| `addons/bungee/`, `addons/rider-plugin/` | Third-party addons, under their own MIT licences. |
| `content/` | The game's resources (without their assets): world, characters, locations, driving, UI. |
| `tests/` | One xUnit project per pure assembly, and headless Godot verification scenes. |
| `tools/` | Command-line tools. |
| `docs/` | [architecture.md](docs/architecture.md), [game-design.md](docs/game-design.md) and the build pipeline. |

## Licence

All rights reserved. The code is published to be viewed only; it may not be copied, modified or used. See
[LICENSE](LICENSE).
