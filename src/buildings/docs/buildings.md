# Buildings

The city map is filled with a holographic skyline: see-through blocks with glowing edges, one per building. They
are presentation only. Nothing in the game knows about them, and they are generated afresh, from a seed, every time
the map loads. The same map and settings always give the same city.

Buildings stand inside the map's **city limits**, which the designer draws with the city map editor's Limit tool
([city-map-editor.md](../../roads/docs/city-map-editor.md)). They keep a margin from every road and from the limits,
so they fill the blocks between the roads and the ring around the outer roads. Without limits, or with limits that
do not enclose an area, the map has no buildings, and the `RoadNetworkNode` warns about it.

## How the city is generated

`BuildingGenerator` (`models/`) does it in a few passes, each about linear in the number of buildings. On the city
map, about 450 buildings take a few tens of milliseconds.

1. **Districts.** `DistrictCount` seeded points inside the limits, each with a lot size and a height. Every place
   takes after the district nearest to it. This is a weighted Voronoi split that is never built: one nearest-point
   lookup per lot. Buildings of a kind cluster, with small towers in one district and big low halls in another.
2. **Lots.** Blue noise: Poisson-disk sampling (`BlipsAndBlops.Sampling.PoissonDiskSampler`), where each disk's radius
   comes from its district, between `MinLot` and `MaxLot`, give or take `LotJitter`. A disk is only placed inside
   the limits and away from the roads. Lots never overlap, and they spread evenly but never on a grid.
3. **Fit.** A rectangle in every lot. It is turned to the nearest road (give or take `AngleJitter`), with a random
   aspect up to `MaxAspect`, and its corners lie on the lot's circle a half `Gap` in, so neighbouring rectangles
   keep the gap. A rectangle that would come closer than `RoadMargin` to a road, or `LimitMargin` to the limits,
   shrinks; one whose shortest side falls under `MinSide` is left out.
4. **Grow.** `GrowPasses` times, in a random order, every rectangle pushes each of its sides out, as far as it can
   up to `MaxLot`. It stops at the gap to a neighbour, a road's margin, the limits, `MaxSide` or `MaxAspect`. This
   closes most of the space the round lots leave, while keeping the sizes varied.
5. **Heights.** Between `MinHeight` and `MaxHeight`, skewed low by squaring a random draw, and scaled by the
   district's height. Most buildings are low, and the towers stand together.

## Drawing

`BuildingsNode` (`nodes/`) only lays the buildings out: after every build it hands them on as blocks standing on the
ground (`BlocksChanged`). A `BlocksNode` under it, from blipsblops' geometry
([blocks.md](../../../addons/blipsblops/geometry/docs/blocks.md)), draws them: every building as one instance of a unit
box in a `MultiMesh`, a single draw call, each instance turned, scaled to the building and stood on the ground. The
footprints are blipsblops' `OrientedRectangle`s.

Its material is a `ShaderMaterial` running `hologram_cuboid.gdshader`, which draws the fill and the edges together.
Because it knows the shape is a box, each fragment works out how far it lies from the nearest edge of its face.
Fragments within `outline_width` pixels of it take `outline_color`, and the rest take `fill_color`. Back faces are drawn
too, so the edges behind show through. The edges stay as wide at any zoom, and no line geometry is needed.

The whole city is one see-through object (`ChunkSize` 0), so Godot sorts it against the markers as one, by the centre
of its bounds, and could blend it over a name nearer the camera than the city's centre. The material's render priority
(-10) puts it before every other see-through thing on the map instead, so the markers' names (priority 0, outlines -1)
always draw over the buildings. The markers' option icons are 2D controls, drawn over the whole 3D view. The names ignore depth, and the buildings write none, so nothing hides a
name.

| Where | Does |
| --- | --- |
| `Buildings.Settings` | The `BuildingsResource` to generate with. Editing it rebuilds the buildings. |
| `Buildings.PreviewInEditor` | Whether the buildings also show in the editor, following every edit of the map. |
| `Buildings/Blocks.Material` | The hologram `ShaderMaterial`. Its `fill_color` and `outline_color` are the faces' and edges' colours, their alpha how see-through they are; `outline_width` the edges' width in pixels; `outline_energy` how brightly the edges glow (above 1 they bloom with the environment's glow); its render priority when the buildings are drawn among see-through things, kept below the markers' names (0) and outlines (-1). |

`BuildingsResource` (`authoring/`) holds the generation settings described above, grouped as *Generation*
(`Seed`, `DistrictCount`, `GrowPasses`), *Lots*, *Clearance* and *Heights*. Lengths are in map units.
`content/buildings/city_buildings.tres` is the city map's. To try another city, change `Seed`. For a denser city,
lower `MinLot` and `MaxLot`. For wider streets, raise `RoadMargin`.

In debug builds, every build prints how many buildings it made and how long it took.

## Custom buildings

Custom buildings are authored static models, placed by moving scene instances in the 3D editor. The reusable
`scenes/custom_building.tscn` accepts any static triangle-mesh `PackedScene` as its **Model**; it has no knowledge of
the tower or of a particular imported node hierarchy. Models may have concave shapes, multiple mesh instances and
multiple surfaces. Their internal transforms, including an offset pivot, are preserved. Animation, skins and blend
shapes are not played: these are presentation-only static buildings.

`scenes/tower.tscn` inherits that component and assigns `content/locations/tower.fbx` as its example model.
The city map places a cyan example beside the roads among the purple cuboids.

### Add another shape

1. Instance `scenes/custom_building.tscn` under `CityMap`, naming it for your building. Alternatively, inherit it
   into a reusable scene and assign **Model** there, as the tower does.
2. Assign your imported model or authored model scene to **Model**. Move, rotate and scale the instance to place
   it beside the roads. Position the model's base on the ground; placement does not automatically change its pivot.
3. Connect the instance's **FootprintChanged(footprint)** signal to **CityMap/Buildings.OnCustomBuildingChanged**.
   Synchronous and deferred connections are both supported. Duplicating an instance within this scene preserves
   its connection; check the connection when copying it into another scene.
4. Connect **RenderChanged(snapshot)** to **CityMap/CustomBuildingOutlines.OnRenderChanged**. Use the same
   shared renderer for every custom building in the map, including copies. Either synchronous or deferred is safe.
5. Expand **Material → Shader Parameters** to edit `fill_color`, `outline_color`, `outline_width` and
   `outline_energy`. The supplied material is local to each scene instance, so changing one instance's colors
   does not recolor the rest. When assigning your own shared material, use **Make Unique** for independent colors.

The same component previews the model in the editor and draws it at runtime. It preserves authored normals,
using the inverse transpose for nested nonuniform transforms; missing normals are generated per face. Source
materials and textures are replaced by the hologram appearance. No barycentric attributes, topology edge masks
or crease settings are needed on individual buildings. The procedural skyline keeps its existing cuboid shader.

The shared **CustomBuildingOutlines** node captures opaque proxies in an isolated `SubViewport`, synchronized to
the active viewport camera (perspective, orthographic or frustum), resolution and placement. Only custom buildings
enter this pass. Ground, roads, procedural buildings and labels never generate detected lines. A Forward+
`CompositorEffect` reads its depth and normal buffers on the GPU and writes line/depth textures. Coverage boundaries
produce silhouettes; depth breaks and sharp normal changes produce inner lines. Depth differences are measured
against the visible surface's tangent plane, so ordinary sloping faces do not acquire lines. Only the nearest
custom surface contributes; transparent fills still show through independently.

The renderer exposes **DepthSensitivity** (default `0.01`, relative to camera-space depth) and
**NormalAngleDegrees** (default `30`). Increase them to suppress minor depth breaks or shallow creases. The
material's `outline_width` remains `1.25` pixels by default, with a supported range of 0–8 pixels; zero hides lines.
`outline_color.a` controls line opacity and `outline_energy` multiplies line RGB. Style changes are detected even
when `ShaderMaterial.SetShaderParameter` does not emit `Changed`.

Lines are drawn after the fill at render priority `-1`, tested against opaque scene depth, before the map's
markers and labels. Keep custom fill materials below `-1`, and marker/label materials at `0` or higher. One
shared nearest-surface capture resolves overlapping custom models using each visible instance's own style.
Capture processing stops when there are no visible custom buildings or no active camera. Resizing recreates GPU
buffers and briefly withholds the overlay until the new size is ready; teardown releases the rendering resources
on the render thread. No pixel data is downloaded during normal gameplay.

**Forward+ is required for these lines.** Other renderers retain the transparent fill, disable capture processing
and show a configuration warning. The normal buffer requirement is why this pass uses opaque proxies rather than
the transparent scene materials. See Godot's [compositor documentation](https://docs.godotengine.org/en/stable/tutorials/rendering/compositor.html).

For a new map, add one `Node3D` named **CustomBuildingOutlines**, attach
`src/buildings/nodes/CustomBuildingOutlineRenderer.cs`, and connect every custom building's **RenderChanged** to
its **OnRenderChanged**. The reusable building scene deliberately owns no renderer, so instances share the pass.
Open the map scene in the primary 3D editor viewport to preview the complete effect; a standalone building scene previews its fill.

The component automatically reserves the model's combined bounding rectangle projected onto the map, rotated
with the instance and expanded by the generator's existing **Gap**. Pitch, roll, nonuniform scale and transformed
ancestors are conservatively enclosed too. Concave buildings therefore reserve empty space inside their bounding
rectangle. Generated buildings avoid reservations during sampling, fitting and growth. Custom buildings are not
automatically moved to avoid roads, the city limits or each other.

Moving or scaling an instance updates its reservation without rebuilding its mesh. Replacing **Model** rebuilds its mesh and reservation. Clearing the model or removing the instance releases its space.
Geometry is generated internally and is not saved into the scene. Replacing the assigned model resource triggers a
rebuild; after editing its contents in another scene tab, reopen the map if that edit did not emit a resource change.

The footprint signal carries a complete bounds/transform snapshot, instance identity and increasing revision.
`BuildingsNode` converts it into map coordinates and coalesces regeneration; stale snapshots cannot restore a
removed reservation. No source-node lookup or synchronous signal reply is required.

## Hookup

`scenes/city_map.tscn` is set up like this; repeat it for another map:

1. Under the `RoadNetworkNode` (`CityMap`), add `Buildings` (`Node3D`, `src/buildings/nodes/BuildingsNode.cs`). Set
   `Settings` to `res://content/buildings/city_buildings.tres`. Keep it at the map's origin.
2. Under `Buildings`, add `Blocks` (`Node3D`, `addons/blipsblops/geometry/nodes/BlocksNode.cs`) with a `ShaderMaterial`
   running `res://src/buildings/nodes/hologram_cuboid.gdshader` at render priority -10 as its `Material`, and
   `ChunkSize` 0.
3. Connect:
   - `Buildings.BlocksChanged(blocks)` → `Buildings/Blocks.OnBlocks`, which draws them;
   - `CityMap.NetworkLoaded(network)` → `Buildings.OnNetworkLoaded`, which builds the city at runtime;
   - `CityMap.NetworkPreviewed(network)` → `Buildings.OnNetworkPreviewed`, which previews it in the editor.
4. Draw the city limits on the network with the Limit tool.

The render signal similarly carries a complete retained mesh, world transform, copied line style, removal state
and independent increasing revision. Published meshes are never modified. The renderer stores revision tombstones
so late deferred snapshots cannot resurrect a removed proxy, and never looks up the source node. Hiding a building
removes its capture until it becomes visible again; its footprint remains reserved.

Run `tests/godot/building-lines-verification.tscn` with a real Forward+ display for rendered regressions. It
saves diagnostic captures to `/tmp/building-lines-*.png`. See [verification commands](../../../tests/godot/README.md).

## Location route highlights

Assign a custom building's **Location** to the location resource represented by its model. The city-map tower
is assigned to Kinashi Tower. Placement and footprint remain authored in the scene.

The map publishes the destination IDs of its nonempty preview and journey routes through the event bus.
Linked buildings blend toward their alternate palette while represented by either route, and return when cleared.
Keyboard selection uses the same preview path as mouse hover. Unreachable and zero-length routes do not highlight.

In the material, set **highlight_fill_color**, **highlight_outline_color**, and **highlight_amount** (0–1).
Both fill and outlines interpolate RGBA in linear color space. **Highlight In Duration** defaults to 0.3 seconds
and **Highlight Out Duration** to 0.5 seconds; interrupted transitions resume from their current value.
**SetHighlightAmount(float)** provides clamped direct control and cancels an active transition.
Runtime materials are private to each building. Existing footprint and render signal connections remain required;
the event bus handles route highlighting automatically.
