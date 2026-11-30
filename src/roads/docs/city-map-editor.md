# City map editor

The city is a **road network**: road nodes the player drives through, roads between them, and the game's
locations, each of which lies at a node. Around it lie the **city limits**, an outline the city's buildings stand in
(see [buildings.md](../../buildings/docs/buildings.md)). The city map editor lays both out in Godot's 3D editor.

## Setting up

1. Build the C# project (Alt+B). The plugin, **City Map Editor**, is enabled in the project settings
   (`addons/city_map_editor/`); if it was disabled, enable it under *Project → Project Settings → Plugins*.
2. Open `scenes/city_map.tscn`. Its root, `CityMap`, is a `RoadNetworkNode` showing `content/roads/city_map.tres`, a
   `RoadNetworkResource`. A large dark `Ground` plane is there only to click on.

   Its `LocationRegistry` is `content/locations/location_registry.tres`, the same registry the world reads (see
   [location-registry.md](../../locations/docs/location-registry.md)): the Location tool offers its locations.

   To start another map, add a `RoadNetworkNode` to any 3D scene and assign it a new `RoadNetworkResource` and the
   location registry. Save the network as its own `.tres` so other features can load it.
3. Select the `RoadNetworkNode`. The 3D viewport's toolbar shows the tools.

Everything lies on the node's ground plane (its local `Y = 0`): moving, rotating or scaling the node moves the whole
map. Hide the transform gizmo (*View → Gizmos*) or switch to a top view (keypad 7) if it gets in the way.

## Tools

| Tool | Click | Notes |
| --- | --- | --- |
| **Select** | Drag a node to move it. | Clicks elsewhere select as usual. |
| **Node** | Click the ground to place a road node. | **Shift+click** also builds a road from the node placed (or clicked) last, so a highway can be drawn point by point. |
| **Location** | Click a node to place the picked location there, or the ground to place it on a new node. | Pick the location from the toolbar's list first; it lists the node's `LocationRegistry`. A location lies at one node: placing it again moves it. |
| **Connect** | Click a node, then another, to build a road between them. | The second node stays picked, so keep clicking to continue the road. Esc, right-click or a click on empty ground stops. |
| **Remove** | Click a road to remove it. Click a location to take it off its node. Click a plain node to remove it and its roads. Click a point of the city limits to remove it. | The element under the cursor turns red. To remove a location's node, click it twice. Nodes and roads win over the limits' points. |
| **Limit** | Click the ground to add a point to the city limits, after the last one. Click an edge to insert a point there. Drag a point to move it. | The limits close themselves: the last point joins the first. Draw them around the outer roads, leaving room for buildings beyond them. |

Every edit is one undo step (Ctrl+Z). Roads have no direction, a road between two nodes is built once, and a node
cannot have a road to itself.

The viewport shows nodes as dots, locations as orange dots with their name, the city limits as a dashed cyan outline
with a square per point, and, while the node is selected, what the cursor points at. The roads, an orange pin per
location and the limits' outline also show when the node is not selected.

## Warnings

The `RoadNetworkNode` shows configuration warnings in the Scene dock for nodes without roads (the player could
never reach them), for roads that form separate networks, for city limits that are missing, have fewer than three
points, cross themselves, or leave a location outside, and for a map that disagrees with its location registry: a
location on the map that the registry does not list (`UnregisteredLocation`), or a registered location that is not on
the map (`UnplacedLocation`). Without a `LocationRegistry` it asks for one.

## Data

| Authoring (`authoring/`) | Runtime (`models/`) |
| --- | --- |
| `RoadNetworkResource`: `Nodes`, `Roads` | `RoadNetwork`, built by `ToRoadNetwork()` |
| `RoadNetworkResource`: `Limits`, (X, Z) points on the ground plane | `CityLimits`, built by `ToCityLimits()`: `Contains`, `DistanceToEdge`, `IsClosedArea` |
| `RoadNodeResource`: `Id` (a GUID), `Position`, `Location` (a `LocationResource`, or none) | `RoadNode`: `RoadNodeId`, `Position`, `LocationId?` |
| `RoadNetworkNode.LocationRegistry` (a `LocationRegistryResource`) | `RoadNetwork.ValidateLocations(registered)` |
| `RoadResource`: `From`, `To` (the node resources) | `Road`: two `RoadNodeId`s, either direction |

`RoadNetwork` is immutable, and every change returns a new network. The editor makes each edit by applying it to the
runtime network, so the rules above live in one tested place, and writes the difference back to the resource: nodes
and roads that did not change keep their resources, changed ones get new ones. `RoadNetwork` is an
`IWeightedGraph` whose cost is the length of each road, so `AStar` with `RoadDistanceScorer`, or `Dijkstra`, route
over it:

```csharp
var network = resource.ToRoadNetwork();
var from = network.NodeAt(new LocationId("docks"))!.Id;
var to = network.NodeAt(new LocationId("tower"))!.Id;
var route = AStar.FindPath(from, to, network, new RoadDistanceScorer(network));
```

`RoadNetwork.RouteBetween(fromLocation, toLocation)` does this for two locations and returns the nodes driven
through, or `null` when either location is not on the map or no roads connect them.

The game draws the network its own way and routes the player over it; see [city-map-game.md](city-map-game.md).
In the editor, the `RoadNetworkNode` raises `NetworkPreviewed(network)` whenever the network or its limits change, so
a preview, such as the buildings, can follow the edits.

## Not yet

- The game world does not hold the network yet.
- Generating streets between the roads.
