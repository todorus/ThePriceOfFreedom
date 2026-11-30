# Location registry

Every location of the game is listed in one place: a `LocationRegistryResource`,
`content/locations/location_registry.tres`. It is read by

| Reader | What it uses the registry for |
| --- | --- |
| `GameWorldResource.LocationRegistry` (`content/world.tres`) | The world's locations: characters may only start, be scheduled or move there. |
| `RoadNetworkNode.LocationRegistry` (`scenes/city_map.tscn`, root `CityMap`) | The locations the city map editor's Location tool offers, and the check that every registered location lies on the map. |

## Adding a location

1. Create a `LocationResource` and save it as its own `.tres`, for example under `content/locations/`. Give it a
   short, stable `Id` writers can type, and a `Name`.
2. Open `content/locations/location_registry.tres` in the Inspector and press **Collect location resources**. It
   recursively collects every standalone `.tres` and `.res` location under `res://`, skipping hidden directories,
   refuses to replace the list when two share an id, and saves the registry. An unsaved or embedded registry must be
   saved by the designer. Entries can also be added by hand.
3. Select the `CityMap` node in `scenes/city_map.tscn`, pick the new location in the Location tool's list and place
   it on the map. Until it is placed, the node warns that it is registered but not on the map.

The world picks the new location up the next time it is built; no second list needs updating. Removing a location
from the registry removes it from the next world, and the map warns until it is taken off the map too.

The registry stores its list, so exported builds never scan the filesystem. `GetLocation(id)` returns the
registered resource, or `null` for an unknown id. The scan is shared with the character registry
(`addons/blipsblops/util/ResourceCollector.cs`).
