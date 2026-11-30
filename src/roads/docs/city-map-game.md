# City map in game

The game shows the same road network the [city map editor](city-map-editor.md) authors, drawn its own way. The editor
keeps its plain render for editing, and the game draws a neon one:

- the city's **buildings** as see-through indigo blocks with glowing edges, filling the city limits around the roads
  (see [buildings.md](../../buildings/docs/buildings.md));
- the roads as glowing **green** lines;
- every location as a glowing green dot with a **marker** hovering above it: its name, a line down to the dot, and
  the **options** the story offers there, as a row of icons between the name and the line: a speech bubble for each
  conversation and an exclamation mark in a circle for each mission that starts there
  ([conversations.md](../../conversations/docs/conversations.md), [missions.md](../../missions/docs/missions.md));
- the **journey** of the option the player points at, in the same neon **pink** as the pointed option, drawn over the
  roads: for a conversation, from where the player is to its location (none if the player is there already); for a
  mission, from its start to its destination, wherever the player is. It draws itself in (in 0.3 s), and fades out
  (in 0.5 s) once nothing is pointed at, so a route still fading can show under the next one as it draws in. While it
  is previewed, the route pulses slightly towards white.

### Looks

Each option's icon has three looks (`MapOptionLook`), drawn from `content/ui/map/`:

| Look | When | Icons |
| --- | --- | --- |
| Normal | Its location is not focused. | `MapConversationNormal`, `MapMissionNormal` (green) |
| Active | Its location is focused, but another of its options is pointed at. | `MapConversationActive`, `MapMissionActive` (indigo) |
| Hover | It is pointed at: under the mouse, or selected with the keys or a controller. | `MapConversationHover`, `MapMissionHover` (pink) |

A focused location's name, dot and line turn pink too, and its dot glows brighter.

### With a mouse

Hover any icon: it turns pink, its location is focused, its description shows as a tooltip, and its journey draws in.
Click it to pick it.

The rows of the list in the top left (see [Without a mouse](#without-a-mouse)) work the same way, but without a
tooltip, as the row already shows the description: hovering one points at its option, on the map as in the list, and
clicking it picks it.

### Without a mouse

The options can be picked with the keys or a controller too (see [controls.md](../../controls/docs/controls.md)).
When the story offers them, nothing is selected.

- Every option offered is **listed in the top left**: a row each, with the option's icon and its description
  (`ListConversationActive`/`ListMissionActive`, or the `…Hover` icons and a pink panel for the one pointed at),
  grouped by location in the order of each location's first option in the story, and in the story's order within a
  location.
- **Up and down** (W/S, ↑/↓, the left stick or the D-pad), or **left and right** (A/D, ←/→) alike, select the previous
  and next option in that list, wrapping around at either end. With nothing pointed at, a step down selects the first
  option and a step up the last.
- **Enter, Space or the controller's A** picks the option selected, as a click would.

The mouse and the keys share one pointer, and the map and the list both show it: the option pointed at looks pink in
both, and its location is focused. Hovering an icon or a row drops the keys' selection, and the next step starts from
the option under the mouse.

### Picking

Not every location has options. While the story offers them, only the locations with options and the one where the
player is show their **head** (name, line and icons); every other marker fades its head out and keeps only its dot.
Once the player picks an option, the other heads fade out too: only the locations of its journey stay, with the route
between them drawn in pink while the player travels and the dialog plays, and where the option takes the player stays
lit. When the story offers the next options, the journey fades out and the heads fade in or out to show where the
player is and what they can do now.

The map also plays a story, by default `content/stories/story/story.ink` (see
[Testing a story in the game](../../story/docs/ink-integration.md#testing-a-story-in-the-game)). Its dialog is shown in a
panel on the right, over the map. While the dialog is in use nothing on the map can be pointed at or picked. When
the story offers conversations and missions, the panel hides, and the player picks one on the map. See
[Map options](../../dialog/docs/dialog-view.md#map-options).

The game moves the player, not the story: a conversation takes the player to its location, a mission to its
destination once its drive is over.

## Trying it

Open the project, press F5 and click **City map** in the start menu. The courier, the example player character,
starts at The Garage, where the story opens with the news. Read on through the dialog until the story offers options
on the map. Move the mouse over an icon to see its journey and its description, or over a row of the list at the top left,
and click it to go. Or press down to step through the options in the list, and Enter or A to pick one.

`tests/godot/map-options-capture.tscn` saves screenshots of the map with options on it (see
[tests/godot/README.md](../../../tests/godot/README.md#map-options-capture)).

## How it works

| Node | Script | Does |
| --- | --- | --- |
| `CityMap` | `RoadNetworkNode` | At runtime, raises `NetworkLoaded(network)` once ready. In the editor it draws the editing render. |
| `GameMap` | `CityMapNode` | Reads the network once, asks the world where the player is, hears the options offered (`MapOptionsOfferedEvent`), is told which is pointed at (`OnOptionHovered(index)`, `OnOptionUnhovered(index)`), and finds its journey (`MapOption.Route`) with `RoadNetwork.RouteBetween` (A*). Raises `RoadsChanged`, `LocationsPlaced` and `RouteChanged`. On a `MapOptionChosenEvent` it raises `JourneyChanged` with the picked option's route, from where the player was when the options were offered, and on the next offer an empty one. Publishes `MapRouteDestinationsChangedEvent` for the [location models](#location-models). A bus participant, so the bus wires it. |
| `Buildings` | `BuildingsNode` | Generates the buildings from the network and its city limits, and draws them. See [buildings.md](../../buildings/docs/buildings.md). |
| `Roads`, `Journey` | `MapLinesNode` | Draw the lines they are given as flat glowing ribbons, every call replacing the lines drawn before; the same lines again change nothing. `Color`, `Energy`, `Width` and `Lift` set the look; the journey's higher `Lift` draws it over the roads. With a `Reveal` (in seconds, 0 by default), new lines draw themselves in, in the order they are given. With a `FadeOut` (in seconds; `Journey` has 0.6), replaced or cleared lines fade away instead of vanishing, under the new ones, so several sets can show at once. With a `PulsePeriod` (in seconds, 0 by default), the current lines pulse `PulseStrength` (0.25) of the way towards `PulseColor` (white) and back; lines fading out stay steady. |
| `Route` | `RoutePreviewNode` | A `MapLinesNode` for the journey of the option pointed at, with its own defaults: `Reveal` 0.3, `FadeOut` 0.5 and `PulsePeriod` 1.2. |
| `Markers` | `LocationMarkersNode` | Places one `Marker` scene per location, at the location's dot, and hands each marker the options at its location with their looks. Decides, with `MapFocus` (`models/`), which markers show their head, which location is focused, which option is pointed at and how each looks, as described above. Reads `Up`/`Left` and `Down`/`Right` (`MapFocus.StepOption`) and `ui_accept` while an offer is open. Hears the list's rows through `OnOptionHovered(index)`, `OnOptionUnhovered(index)` and `OnOptionPressed(index)`, as it hears the icons. Raises `OptionHovered(index)` and `OptionUnhovered(index)` as the option pointed at changes, and `ListedOptionsChanged(options)` with every option offered. A press on an icon or a row, or `ui_accept`, publishes `MapOptionChosenEvent`. A bus participant, so the bus wires it. |
| `UI/OptionList` | `MapOptionsNode` | The list in the top left: a [list node](../../../docs/architecture.md#list-nodes-mandatory) with one row scene per option (`Conversation` = `scenes/map/option_conversation_row.tscn`, `Mission` = `scenes/map/option_mission_row.tscn`). |

The player is wherever the world's player character is (`GameWorldResource.PlayerCharacter`, see
[schedules.md](../../world/docs/schedules.md)). The map asks for the world when the scene is set up and follows every
change, so where a conversation's journey starts follows the player.

All map nodes stay at the `CityMap` node's origin: positions are relative to the map.

### The marker scene

`scenes/location_marker.tscn` shows one location. Its root sits on the location; how high the marker hovers is
authored in the scene by moving `Head`:

```
LocationMarker  (LocationMarkerNode)  on the location; raises NameChanged, ColorChanged, GlowChanged, DotLiftChanged,
│                                     HeadTransparencyChanged, HeadVisibleChanged, OptionsChanged, OptionHovered,
│                                     OptionUnhovered, OptionPressed
├── Dot         (MarkerDotNode)       the location's dot; ColorChanged → ShowColor, GlowChanged → ShowGlow,
│                                     DotLiftChanged → ShowLift
└── Head        (MarkerStemNode)      the hover offset; draws a line down to LocationMarker's origin; ColorChanged → ShowColor,
    │                                 HeadTransparencyChanged → ShowTransparency, HeadVisibleChanged → set_visible
    ├── Name    (Label3D)             NameChanged → set_text, ColorChanged → set_modulate,
    │                                 HeadTransparencyChanged → set_transparency; offset up, above the icons
    └── OptionsAnchor (ScreenAnchorNode)  where the head appears on screen: ScreenPositionChanged →
        │                                 Options.OnScreenPositionChanged, OnScreenChanged → Options.set_visible
        └── Options (ScreenFollowerNode)  a Control standing on that point; HeadTransparencyChanged → ShowTransparency
            └── Icons (MapOptionsNode)    an HBoxContainer anchored to Options' bottom centre; OptionsChanged →
                                          ShowOptions; OptionHovered/OptionUnhovered/OptionPressed → LocationMarker's
                                          OnOptionHovered/OnOptionUnhovered/OnOptionPressed
```

`Icons` is a [list node](../../../docs/architecture.md#list-nodes-mandatory): `Conversation` =
`scenes/map/option_conversation_icon.tscn` and `Mission` = `scenes/map/option_mission_icon.tscn`, each a
`MapOptionButtonNode` (a `TextureButton`) with its `NormalTexture`, `ActiveTexture` and `HoverTexture`. A button never
takes the GUI's focus, so the keys keep stepping through the map. The icons are 2D controls, drawn over the 3D map;
`ScreenAnchorNode` and `ScreenFollowerNode` (`addons/blipsblops/util/`) keep them on the marker's head as the camera
sees it.

The marker has one colour, for its name, dot and line. `LocationMarker` raises `ColorChanged(NormalColor)` (neon
green), and `ColorChanged(HoverColor)` (neon pink) while it is lit: while its location is focused (`SetFocused`), or
while it is where the option picked takes the player (`SetDestination`). Along with the colour it raises
`GlowChanged` (`NormalGlow` or `HoverGlow`, the dot's emission strength) and `DotLiftChanged`. The dot's material is
local to the scene, so each marker changes only its own dot. Keep the colours saturated, like the roads' green: a light
colour glowing above 1 in every channel turns white.

`ShowOptions(options)` passes the options at the location, with their looks, on to the icons. The icons tell the
marker when the mouse enters, leaves or presses one, with the story's index of the option, and the marker passes that
on to `LocationMarkersNode`.

`SetShown(false)` fades the head out over `FadeDuration` (0.4 s, set on `LocationMarker`), so only the dot stays;
`SetShown(true)` fades it back in. Through the fade it raises `HeadTransparencyChanged(transparency)`, from 0
(shown) to 1 (gone), and `HeadVisibleChanged` turns the head on before it fades in and off once it has faded out. A
fade starts from wherever a running one had got to.

`LocationMarkerNode.ShowLocation(LocationResource)` is called once by `LocationMarkersNode`; it raises
`NameChanged` with the location's name. To show more about a location, add a signal there and a node in the scene
that listens to it.

The option rows of the list in the top left (`scenes/map/option_*_row.tscn`) are `MapOptionRowNode`s: a panel with an
icon and the description, whose `ActiveIcon`/`HoverIcon`, `ActiveStyle`/`HoverStyle` and
`ActiveTextColor`/`HoverTextColor` follow the option's look. They tell the list when the mouse enters, leaves or
presses one (`IMapOptionInput`), like the icons, but show no tooltip; their children ignore the mouse.

## Hookup

`scenes/city_map.tscn` is set up like this; repeat it for another map:

1. Under the `RoadNetworkNode`, add `GameMap` (`Node3D`, `CityMapNode.cs`), `Roads` and `Journey` (`Node3D`,
   `MapLinesNode.cs`), `Route` (`Node3D`, `RoutePreviewNode.cs`) and `Markers` (`Node3D`, `LocationMarkersNode.cs`, `Marker` = `res://scenes/location_marker.tscn`).
2. Set `Roads.Color` to neon green `(0.2, 1, 0.35)` and `Route.Color` and `Journey.Color` to neon pink
   `(1, 0.15, 0.75)`, with a higher `Lift` on `Route` and `Journey`, and a `FadeOut` on `Journey`.
3. Under the `UI` `CanvasLayer`, add a `VBoxContainer` named `OptionList` (`MapOptionsNode.cs`, `Conversation` =
   `res://scenes/map/option_conversation_row.tscn`, `Mission` = `res://scenes/map/option_mission_row.tscn`) in the
   top left, with **Mouse > Filter** *Ignore* (its rows still take the mouse).
4. Beside `Mission`, add a `Node` named `Conversation` (`ConversationNode.cs`); see
   [conversations.md](../../conversations/docs/conversations.md#hookup).
5. Connect:
   - `CityMap.NetworkLoaded(network)` → `GameMap.OnNetworkLoaded`
   - `CityMap.NetworkLoaded(network)` → `Buildings.OnNetworkLoaded`, and `CityMap.NetworkPreviewed(network)` →
     `Buildings.OnNetworkPreviewed` for the editor preview (add `Buildings` as in
     [buildings.md](../../buildings/docs/buildings.md#hookup))
   - `GameMap.RoadsChanged(segments)` → `Roads.ShowSegments`
   - `GameMap.RouteChanged(segments)` → `Route.ShowSegments`
   - `GameMap.JourneyChanged(segments)` → `Journey.ShowSegments`
   - `GameMap.LocationsPlaced(positions, locations)` → `Markers.OnLocationsPlaced`
   - `Markers.OptionHovered(index)` → `GameMap.OnOptionHovered`
   - `Markers.OptionUnhovered(index)` → `GameMap.OnOptionUnhovered`
   - `Markers.ListedOptionsChanged(options)` → `UI/OptionList.ShowOptions`
   - `UI/OptionList.OptionHovered(index)` → `Markers.OnOptionHovered`
   - `UI/OptionList.OptionUnhovered(index)` → `Markers.OnOptionUnhovered`
   - `UI/OptionList.OptionPressed(index)` → `Markers.OnOptionPressed`
6. For the glow, add a `WorldEnvironment` with Glow on.
7. For the story and its dialog panel, see [Map options](../../dialog/docs/dialog-view.md#map-options).

The map only works in the game, loaded by the main scene's `SceneSwitcher`: that is where the event bus and the
world are (`scenes/main.tscn`, whose `WorldState.World` is `res://content/world.tres`).

### Location models

Custom building instances can represent locations by assigning their **Location** resource.
Kinashi Tower's existing tower instance is linked this way. Models blend their fill and outline to a
second material palette while a nonempty preview or chosen journey leads to that location, then blend back when
cleared. The mouse and the keys share this behavior. See [location route highlights](../../buildings/docs/buildings.md#location-route-highlights).
