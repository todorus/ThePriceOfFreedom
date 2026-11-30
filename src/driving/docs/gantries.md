# Gantries

Now and then a sign gantry spans the highway. Its two bases are solid round pillars that fill the shoulders, so the
outside of the highway, where no traffic can change lane to, still has something to dodge. Each gantry carries two
signs, picked at random from a collection a designer fills.

**Glancing off.** A base is a cylinder centred on the wall's inner face, as wide in radius as the shoulder, so its
front reaches exactly to the lane's edge and its back half is buried in (and pokes out past) the wall. The bike can
never get between a base's centre and the wall, so it never meets one head-on: every hit is a glancing blow that slides
it round the front of the base and back into the outer lane, losing some speed on the way, rather than stopping it.

Where the base meets the wall, the two form a square corner, and a bike steering out against the wall would slide into
it and stay there. So an invisible **wedge** fills that corner, in front of the base and behind it. Its face runs from
the wall to the base at `25°` to the wall, and meets the base's round side tangentially, so wall, wedge and base make
one smooth slope. The bike steers at most `MaxSteerAngle` (0.3 rad, 17°) off the road, far less than the 65° that would
hold it against a 25° slope. So a bike pressed against the wall is always slid along the wedge, round the base and back
into the lane, and once it rides straight on again it gets clear.

## How it works

| Part | Model (`models/`, pure, tested) | Node (`nodes/`) |
| --- | --- | --- |
| Where the gantries stand | `GantryLayout`, `GantrySettings`, `GantryPlacement` | `GantriesNode`, in `scenes/driving/driving.tscn` |
| Which sign hangs in a slot | `SignPick` | `SignSlotNode` |
| The lattice trusses | `TrussGeometry`, `TrussSettings` | `TrussBakerNode`, in `scenes/gantry/truss_baker.tscn` (editor only) |
| Passing the gantries down the prefab | — | `GantryFrameNode`, `GantryFramesDto` |
| Drawing and colliding | — | `GantryMultiMeshNode`, `GantrySolidNode` |

**Placement.** `GantryLayout` places a gantry every `Spacing` (400 m) give or take `SpacingJitter` (±40%), from
`EndMargin` (20 m) in from the spine's start to as far in from its end, along every full-width stretch of the road. None
stands over a branch of a split or a road merging in, nor where new lanes are still opening
([detours.md](detours.md)); as the road is built on, the gantries already standing stay. Within `StartClearance` (150 m) of where the
bike starts there is none, so the bike never starts against one. Each gantry stands square to the spine where it
stands, faces the direction of travel, and gets a seed for its signs. The places along the spine are the same for both
directions of travel; only which way they face changes.

**The frame.** A gantry's origin is on the spine at road height. Its **−Z is the direction of travel**, so **+Z faces
the drivers coming at it**; +Y is up and **+X is their right**. Signs therefore face oncoming traffic and turn round
with the direction of travel. From the driving camera, which looks across the road, a sign is seen edge-on.

**One prefab, every gantry.** `GantriesNode` instances the gantry prefab (`GantryScene`) once, as a template, and
hands its root where every gantry stands (`OnPlaced`, a `GantryFramesDto`): one transform per gantry, and its seed.
The prefab passes it down through its own scene connections: each `GantryFrameNode` (the root of the gantry, of a
column and of the span) turns the frames into its own space and re-emits them with `Placed`. The parts at the bottom
then set every gantry up at once, and once per drive:
- `GantryMultiMeshNode` draws its mesh for every gantry: one `MultiMesh` instance each, so every part of every gantry
  along the road is one draw call. In the editor it shows the one instance the prefab is authored with; in the game it
  draws nothing until the gantries are placed.
- `GantrySolidNode` holds its `Shape` once for every gantry, as a shape owner of one static body. The bike runs into
  it like into a wall; traffic never comes near the shoulders.
- `SignSlotNode` hangs a sign in every gantry's copy of the slot, picked with `SignPick` from the gantry's seed and the
  slot's `Slot`, so the two slots pick apart. Signs are scene instances, since they hold text and differ per gantry.

Nothing in the prefab looks another node up: a part only needs the frames it is handed, so every connection may be
deferred.

**Trusses.** The columns and the span are lattice trusses: four chords along the corners, a square of ties between
every two bays and a diagonal across every bay on each face, zig-zagging from bay to bay. `TrussBakerNode` builds one
with `TrussGeometry` and saves it as a mesh file; the game only loads the file.

## Editing

The prefabs are in `scenes/gantry/`:

| Scene | Holds |
| --- | --- |
| `gantry.tscn` | The whole gantry: `ColumnLeft` and `ColumnRight` (instances of the column, the right one turned round) and `Span`. |
| `gantry_column.tscn` | `Base` (the drawn pillar, a cylinder), `Solid` (its collision), `Wedge` (the invisible wedge between it and the wall) and `Truss` (the vertical truss), standing on the shoulder. |
| `gantry_span.tscn` | `Truss` (the horizontal truss) and the sign slots `SignLeft` and `SignRight`. |
| `signs/*.tscn` | Placeholder signs. |
| `truss_baker.tscn` | The truss bakers. Not part of the game. |

The gantry is built for the default cross-section in `content/driving/driving.tres`: four 3.6 m lanes and 1.2 m
shoulders: the columns stand on the walls' inner faces at ±8.4 m (`HalfWidth`), the bases' radius is the shoulder's
width (1.2 m), and the span is 17.6 m long (twice `HalfWidth`, plus the 0.8 m column truss). Changing the lanes or
shoulders means moving the columns, resizing `Base` and `Solid`'s `Shape` to match, and baking a span of the new
length. Keep each base centred on the wall: that is what makes every hit glance off it.

The wedge's shape is `content/driving/gantry/base_wedge.tres`, a `ConvexPolygonShape3D` in the column's space: x
towards the road, from the wall's inner face; z along the wall; y from −0.7 to 0.7, since `Wedge` stands 0.7 m up, as
`Solid` does. For a base of radius `r` and a slope of `α` to the wall, it holds these eight points, at y = ±0.7:
- the two points where the slope meets the base: (`r·cos α`, ±`r·sin α`);
- the two tips, buried `d` (0.2 m) into the wall along the slope: (−`d`, ±(`r / sin α` + `d / tan α`)).

With r = 1.2 and α = 25°, those are (1.0876, ±0.5071) and (−0.2, ±3.2683). The shape runs both ways along the wall, so
it works for `ColumnRight`, which is turned round. A new base radius means new points. A smaller `α` makes a longer
wedge that costs the bike less speed.

- **Move a sign.** Move `SignLeft` or `SignRight` in `gantry_span.tscn`. A sign hangs with its origin on the marker,
  turned with it. `Preview` shows a sign there in the editor only.
- **Add a sign.** Make a scene with a `Node3D` root whose origin is the middle of the panel's back, with the panel's
  front facing +Z, and add it to `Signs` on the `Gantries` node in `scenes/driving/driving.tscn`. Every sign is as likely as
  any other. An empty `Node3D` scene in the collection leaves a slot empty now and then.
- **Add a slot.** Add a `SignSlotNode` to `gantry_span.tscn` with a `Slot` of its own, and connect `Span.Placed` to its
  `OnPlaced`.
- **Reshape a truss.** Select `ColumnTruss` or `SpanTruss` in `truss_baker.tscn`, change its length, cross-section,
  bay length or member thicknesses, and press **Bake** in the Inspector. It updates the mesh file in place, so the
  prefabs follow. Every truss runs along the mesh's X, centred: the column turns its truss upright.
- **Restyle.** The materials are the `material_override`s of the `Base` and `Truss` nodes. Any mesh can replace a baked
  truss or the base's cylinder: set it as the `Mesh` of the node's `MultiMesh`.
- **Add a part.** Add a `GantryMultiMeshNode` (with a `MultiMesh` holding one instance at the identity and a mesh) or a
  `GantrySolidNode` (with a `Shape`) to a prefab, and connect that prefab root's `Placed` to its `OnPlaced`. A nested
  prefab needs a `GantryFrameNode` root, connected from its parent's `Placed` in the same way.

How often the gantries stand is in `content/driving/gantries.tres` (`GantryResource`): *Placement*'s `Spacing`,
`SpacingJitter`, `StartClearance` and `EndMargin`. Where they stand, and their signs, follow from the drive's gantry seed
(`Drive.SeedFor(DriveSeedPart.Gantries)`), so they differ from drive to drive.

## Scene hookup

1. In `scenes/driving/driving.tscn`, a child `Gantries` (`Node3D`, `GantriesNode.cs`) at the origin, with `Settings` set to
   `content/driving/gantries.tres`, `GantryScene` to `scenes/gantry/gantry.tscn` and `Signs` to the sign scenes.
2. Connect `Driving.Prepared(drive)` → `Gantries.OnPrepared`.
3. Inside `gantry.tscn`, `Gantry.Placed` → `ColumnLeft.OnPlaced`, `ColumnRight.OnPlaced` and `Span.OnPlaced`. Inside
   `gantry_column.tscn`, `Column.Placed` → `Base`, `Solid`, `Wedge` and `Truss`'s `OnPlaced`. Inside `gantry_span.tscn`,
   `Span.Placed` → `Truss`, `SignLeft` and `SignRight`'s `OnPlaced`.
