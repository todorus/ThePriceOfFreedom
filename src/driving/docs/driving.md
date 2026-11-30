# Driving

The drive between two locations: 2.5D arcade highway racing, seen from high to the side of the road, after
_Speed Demons 2_. For now it is its own scene, `scenes/driving/driving.tscn`, opened from the start menu's **Driving** button for a
drive of 3 km (or with F6 in the editor); once the bike reaches the target the scene slows to a stop, fades out and goes
back to the start menu. A mission on the city map opens the same drive and comes back to the map
([missions.md](../../missions/docs/missions.md)). Cars are boxes and the bike is a capsule;
those shapes are also what collides.

## How it works

| Part | Model (`models/`, pure, tested) | Node (`nodes/`) |
| --- | --- | --- |
| The drive | `Drive`, `DrivingSettings` | `DrivingNode`, the scene root; `DriveButtonNode` opens it |
| The distance left (hidden for now) | `DistanceReadout`, `DistanceUnit` | `RemainingDistanceNode`, in `scenes/remaining_distance.tscn` |
| The nav display, in the bottom corner opposite the speedometer | `RouteNavigation`, `NavReadout`, `NavIcon`, `NavGuidance` | `NavigationNode`, `NavIconsNode`, in `scenes/navigation.tscn`; `NavLaneNode`, in `scenes/nav_lane.tscn`; `scenes/nav_finish.tscn`; `NavSpinnerNode`, in `scenes/nav_rerouting.tscn` |
| The drive's clock and the countdown to its time limit | `Countdown`, `CountdownReadout` | `DriveClockNode`, in `scenes/drive_clock.tscn` |
| The input instructions, top left ([controls.md](../../controls/docs/controls.md#input-instructions)) | `InputScheme`, `InputSchemeTracker` (`controls/`) | `InputInstructionsNode`, in `scenes/driving_input_instructions.tscn` |
| The arrival | `ArrivalSettings`, `ArrivalSequence` | `ArrivalNode`, `ScreenFadeNode`, in `scenes/arrival.tscn` |
| The road's centre line | `HighwaySpine`, `SpineGenerator`, `SpineSettings`, `RoadFrame` | — |
| The road, its lines, walls and deck | `HighwayLayout`, `HighwayGeometry`, `RoadPiece`, `PieceGeometry` | `HighwayNode` |
| Splits, detours and the way back ([detours.md](detours.md)) | `RoutePlan`, `RouteProgress`, `RouteNetwork`, `RouteGenerator` | `DrivingNode` |
| The chevrons on the correct lanes before a split (no longer in the scene) | `LaneGuide`, `GuidanceSettings` | `LaneGuideNode` |
| The sign gantries over it | `GantryLayout`, `GantrySettings`, `SignPick`, `TrussGeometry` | `GantriesNode` and the prefabs in `scenes/gantry/` ([gantries.md](gantries.md)) |
| The towers either side | `Skyline`, `SkylineSettings`, `SightClearance` | `SkylineNode` lays them out, a `BlocksNode` draws them, in `scenes/skyline.tscn` |
| The fog below | — | `UnderFogNode`, in `scenes/under_fog.tscn` |
| The traffic | `TrafficPattern`, `TrafficFlow`, `LineWatch`, `TrafficSettings` | `TrafficNode` |
| Traffic authoring and car instances | — | `CarSpawnerNode`, `CarNode`, `CarPaintMeshNode` |
| The bike | `Bike`, `BikeSettings`, `BikeState`, `BikeInput` | `BikeNode` |
| The bike's lean | `BikeLean`, `BikeLeanSettings` | `BikeLeanNode` (`Bike/Lean` in `scenes/driving/bike.tscn`) |
| The bike's light trail | `LightTrail`, `LightTrailSettings` | `BikeTrailNode` |
| The headlights | Native scene resources | `SpotLight3D` beams and emissive meshes in `bike.tscn` and the traffic car scenes |
| The camera | `CameraFraming`, `CameraSettings` | `DrivingCameraNode` |
| The speedometer | `SpeedReadout`, `SpeedometerSettings`, `SpeedUnit` | `SpeedometerNode`, in `scenes/speedometer.tscn` |
| The HUD, mirrored on a drive to the left | `TravelDirection` | `DrivingNode.MirroredChanged`; `MirroredPlacementNode`, `MirroredTextureNode` (blipsblops `util/`); `InputInstructionNode` (`controls/`) |
| The motion blur | `MotionBlurSettings` | `MotionBlurNode`, `MotionBlurScreenNode`, `MotionBlurMaskNode`, in `scenes/motion_blur.tscn` |
| The engine sound | `EngineRevs`, `EngineSettings` | `EngineSoundNode` and `BikeEngineAudio` (`bike_engine_audio.gd`, the bungee addon's `BungeeEngineAudio`), in `scenes/engine_sound.tscn` |
| The skid and the burnout smoke | `SkidSettings` | `SkidNode`, `BurnoutSmokeNode`, and the engine sound's skid |

**Distance and forks.** A drive is asked for two things: how far it goes, from where the bike starts to the target,
and how many times its route splits. The scene starts from a `DriveRequestedEvent(Distance, Forks)` (3000 m and 2
forks unless asked otherwise), which is the argument of the scene change that opens it
([scene-switching.md](../../../addons/blipsblops/scenes/docs/scene-switching.md)): the start menu's **Driving** button is
a `DriveButtonNode`, which asks for its `Distance` and `Forks`, as a mission's `MissionNode` does. `DrivingNode`
generates the drive when the request comes, not in `_Ready`, and ignores a distance that is not above 0. Played on its
own (F6) there is no bus to ask it, so it drives its `StandaloneDistance` and `StandaloneForks` (3000 m, 2) instead.
The distance is full-width road only: the forks divide it into equal stretches (`RoutePlanner.Evenly`), and every
junction, a fork's branch and how it joins up again, comes on top of it. So a drive always has exactly the forks it
asks for, however short it is ([detours.md](detours.md)). A highway with an odd number of lanes never splits, and
`DrivingNode` warns when it is asked to.

**Seed.** Every drive is a new one, but only in what it is not asked for. Before it builds any road or traffic,
`DrivingNode` picks the drive's seed: the request's `DriveRequestedEvent.Seed` if it names one, otherwise a fresh random
one (F6: `StandaloneSeed`, 0 for a fresh one). It keeps it on the drive (`Drive.Seed`) and publishes
`DriveStartedEvent(Seed, Distance, Forks, Generation)`, so telemetry records it. Every part of the drive that varies
takes its own seed from it (`DriveSeed.For`, `Drive.SeedFor`): how the spine curves and how each junction joins up
again (`DrivingSettings.Seeded`), which fork of each split is correct, the traffic, where the gantries stand and the
skyline. The seed never changes the distance, the number of forks or where they are. The same distance, forks and seed
always give the same drive, so a reported drive plays again by asking for it with the seed from telemetry, or by
setting `StandaloneSeed`. No resource carries a seed of its own.

The highway is as long as the drive needs: the bike's start inset
(`StartDistance`, 30 m), the distance, and `RunOut` (500 m) on past the target, so the road looks endless. That is
further than the bike rolls while the arrival slows it down at top speed, plus as far as the camera sees ahead on the
widest screen; a test keeps it so. The highway's length follows from the distance; the *Highway* settings no longer
have one of their own. The route splits on the way ([detours.md](detours.md)), so distances along the drive are path
distances: how far the bike has ridden along the road from where it starts (0), whichever forks it took. `Drive` knows
how far is left from any path distance (`Remaining`, 0 at and past the target), counting every detour taken but no
junction: through a junction the distance left holds still. The bike's `Moved` carries its path distance.

**Distance left.** The distance to the target used to sit in the bottom-right corner, opposite the speedometer. The nav
display has that corner now, so the `RemainingDistance` layer is hidden; it is still in the scene and still wired, and
comes back in a later update. The bike tells it where it is after every move (`Moved`), and `DistanceReadout` reads it
in kilometres down to 1 km (`2.4 km`) and in tens of metres for the last one (`850 m`), or, with `Unit` set to miles, in
tenths of a mile down to 0.1 mi and in tens of feet below it. It rounds up, so it reads 0 only once the bike is there.

**Nav display.** A panel in the bottom corner opposite the speedometer (bottom right on a drive to the right, bottom
left on one to the left, see *Direction*) shows what comes next from the first frame on. Before a split it shows one arrow per lane, top to bottom: the lanes of the far fork (screen up) first, then
the near fork's. The correct fork's lanes are white (`CorrectTexture`), the detour's grey (`WrongTexture`). Below them
is how far the split is. Once no split is left, it shows the finish (`scenes/nav_finish.tscn`) and how far the target is.
`RouteNavigation` works it out from the route's plan, not from the road as far as it is built, so the first split
shows before its road is. It moves on to the next instruction as the bike comes out of the leg of the fork it took
(the end of its branch, where the road widens or merges again), not as the bike goes into the fork. From where the road
splits until then the distance would be 0 or less, so the panel shows that split's lanes without a distance. The
distance reads as the distance left does (`DistanceReadout`, in `Unit`). The icons sit in a `VBoxContainer`
with `NavIconsNode`, a [list node](../../../docs/architecture.md#list-nodes-mandatory): `NavigationNode` hands it the
icons (`NavIconsDto`), and it shows one `Lane` scene per lane (`scenes/nav_lane.tscn`, `NavLaneNode`, told whether the
lane is the correct fork's) or one `Finish` scene (`scenes/nav_finish.tscn`), which stands in for all lanes. The
container takes all the panel's height the label leaves and centres them, so any number of icons fits. A
lane-closure icon (a cross) is still to come.

**Rerouting.** Out of the leg of a wrong fork, the nav display does not go straight on to the detour's own split. It
first reroutes: the panel shows only a progress indicator, centred (`scenes/nav_rerouting.tscn`, for now a spinner,
`NavSpinnerNode`), and hides the icons and distance. It reroutes for `RerouteSeconds` (3 s) or until the bike has ridden
`RerouteDistance` (1 km) past the leg's end, whichever comes first, and never on past the next split, so the bike
always sees a split's lanes before it gets there. `NavGuidance` works this out, told the bike's path distance and how
much time has passed; the correct fork never reroutes, and each wrong fork reroutes once.

**Time limit.** A drive may have a deadline: `DriveRequestedEvent.TimeLimit`, which a mission sets from its `time`
argument ([missions.md](../../missions/docs/missions.md)), and `Drive.TimeLimit` carries it on every version of the
drive. `DriveClockNode` is the drive's clock on every drive, with or without a limit:

- **The physics step owns the time.** Each `_PhysicsProcess` moves its `Countdown` on by the step (`Tick`), so the
  clock follows the simulation, including its slowing down on arrival. `Countdown` keeps the elapsed time in seconds,
  so a long drive in 1/60 s steps does not fall behind.
- **Every frame shows it.** `_Process` shows `Countdown.Shown`: the time left as of the last step, less the part of
  the step under way that has passed (`Engine.GetPhysicsInterpolationFraction()` times the last step). It never runs
  ahead of the clock by more than that step, and never shows more time than the clock holds, so the milliseconds run
  smoothly without the frame being the authority.
- **The countdown** shows only on a drive with a limit, at the top centre, as minutes, seconds and milliseconds
  (`16:39.873`, `CountdownReadout`). It rounds up, so it reads `0:00.000` only once the time has run out. The font
  is not monospaced, so each unit is its own label (`CountdownReadout.Parts`: minutes, seconds, milliseconds), its
  digits centred in a fixed width that just fits its widest value at size 44 (50 px for two digits, `00`, and 75 px
  for three, `000`), with the `:` and `.` between them in labels of their own: the separators keep their places, and
  only the digits change. A narrower width would sit tighter, but a wide value would then outgrow it and push the
  separators aside. More than 99 minutes still shows, only wider.
- **When the time runs out**, the drive has failed: the clock stops at `0:00.000`, publishes
  `DriveTimeExpiredEvent(Limit, Path)` and raises `Failed(generation)`, once. Reaching the limit exactly is too late.
- **When the bike arrives in time**, the drive is completed: the clock stops, publishes
  `DriveFinishedEvent(Elapsed, Limit, DeadlineMet)` and raises `Completed(generation)`, once. It does this on every
  drive, with or without a limit, and `DeadlineMet` is always true, since a late drive never finishes.

**Race outcome.** The clock keeps the drive's `Race` (`models/Race.cs`), a one-way state machine:

```
            time runs out (Tick)
          ┌──────────────────────► Failed     FAILURE dialog: Restart / Exit to main menu
 Driving ─┤
          └──────────────────────► Completed  COMPLETED title, then the arrival goes on as ever
            bike arrives (Arrive)
```

Whichever comes first decides it. Once the race has left `Driving`, neither the clock nor the bike changes it: a bike
that rolls over the finish during the failure's slow-down finishes nothing, and the time running out during the
arrival fails nothing, as the clock has stopped. The clock's `Completed` and `Failed` signals carry the drive's
`Generation`, so the arrival and the drive result ignore another drive's, and every connection may be deferred.

- **Failed.** The arrival plays its slow-down alone (`ArrivalSequence.SlowDown`): the simulation slows to a pause over
  `SlowDownTime` and stays there, without a fade. `DriveResultNode` (`scenes/drive_result.tscn`) shows a big FAILURE
  dialog, with Restart focused, and locks the scene's pause menu (`PauseLockRequestedEvent`), so Esc no longer opens
  it. The drive never finishes, so a mission's story does not go on ([missions.md](../../missions/docs/missions.md)).
  **Restart** asks for the scene again with the very `DriveRequestedEvent` it started from (the path it heard in
  `SceneChangedEvent`), so the drive starts over with the same distance, deadline, destination and scene to return to,
  and a mission waiting on it carries on once that drive is completed. **Exit to main menu** asks for the start menu.
  Only the first press asks. The time scale is set back to 1 when the scene leaves the tree.
- **Completed.** The drive result shows a big COMPLETED title, without buttons, under the arrival's fade, and the
  arrival plays out as below.

**Arrival.** Once the clock has completed the race (its `Completed`), `ArrivalNode` publishes `DriveArrivedEvent` and plays out the
`ArrivalSequence` over real time: the whole simulation (`Engine.TimeScale`) slows evenly from full speed to a pause over
`SlowDownTime` (2 s), so the bike rolls on half the distance it would have covered, the paused picture holds for
`HoldTime` (0.3 s), and the screen fades to black over `FadeTime` (0.5 s). Then it asks, once, for the scene the drive
asked to return to (`DriveRequestedEvent.ReturnScene`, the city map for a mission), or its `NextScene`, the start menu,
when the drive names none. It follows the wall clock, since the process delta is scaled by the time it slows down. The time
scale stays at 0 behind the black screen until the scene leaves the tree, when it is set back to 1, so nothing runs on
while the next scene loads. The fade is a black `ScreenFadeNode` on the arrival's own layer (10), above the HUD.
`NextScene` is a path rather than a scene, because the menu that opens the drive is where it goes back to, and a scene
cannot hold the scene that holds it.

**Spine.** The highway is built around a spine: a smooth curve (Catmull-Rom) through control points, resampled at
even spacing, so a distance along it, its direction and its side (`NormalAt`, always screen up) are found at once,
and any point can be projected onto it. The spine always runs towards screen right. Until the city map supplies the
route, `SpineGenerator` lays out the control points from the drive's spine seed: every `ControlSpacing` the road turns towards a new
heading by at most `MaxBend`, and never further than `MaxDrift` from screen right, so it weaves but always reads as
running across the screen. Where the route splits, every road is a section with a spine of its own that carries on
from the one before it (`SpineGenerator.Continue`); see [detours.md](detours.md).

**Highway.** Four lanes (by default), all one way, a shoulder on either side and a wall beyond each, plus a wall
across either end. Lane 0 is nearest the camera. The road is built from pieces (`PieceGeometry`, with
`HighwayGeometry`'s parts), 100 m at a time, so stretches off screen are culled; as the road is built on past a fork,
only the new pieces are built, a few stretches a frame from geometry worked out ahead
([detours.md](detours.md)), and the pieces dropped behind the bike are freed. The walls are solid
(`ConcavePolygonShape3D`), the road is not, since nothing on it falls.

**Deck.** The highway hangs high above the city, so the road has thickness: a deck hangs under it, `DeckDepth`
(2.5 m) deep, from the outer face of either wall, with an underside and a face across either end. Along the bottom of
either side runs a thin trim, `TrimHeight` (0.25 m) tall, that glows (`TrimGlow` on `HighwayNode`, above 1, so the
scene's glow blooms it). The deck is presentation only: nothing collides with it.

**Gantries.** Now and then, every `Spacing` (400 m, ±40%), a sign gantry spans the highway, but never within
`StartClearance` (150 m) of where the bike starts. Its bases are solid round pillars that fill both shoulders, centred on the
walls, so riding the outside of the highway is not free either: a bike that hits one glances off back into the lane; its two signs face oncoming traffic, picked at random from a collection.
Every part of every gantry is drawn by one static `MultiMesh`, and the trusses are baked lattice meshes. See
[gantries.md](gantries.md).

**Skyline.** Towers stand either side of the highway on the ground `GroundDepth` (160 m) below the road, so the far
ones rise high above it and the road runs between them. The road, from `EndPadding` (160 m) before its start to as far
past its end, is cut into blocks `BlockLength` (110 m, ±`BlockJitter`) long with `StreetWidth` (14 m) cross streets
between them. On either side, a block is a strip along the road from `Clearance` (4 m) past the wall's outer face,
`NearDepth` (26 m, about as far as the camera) deep towards the camera and `FarDepth` (220 m) deep beyond.

`Skyline` lays every strip out in road coordinates: distance along the spine and offset away from it. There the strip
is a plain rectangle, so keeping clear of the road is keeping above an offset. Every block is a district of its own,
with its own lot size and height. The passes are its own, the highway's, though they echo the city map's
([buildings.md](../../buildings/docs/buildings.md)):
1. **Lots.** Blue noise over the strip (blipsblops' `PoissonDiskSampler`), between `MinLot` and `MaxLot` (7 and 20 m,
   ±`LotJitter`) but never wider than half the strip's depth, so the near strip still holds a row of towers.
2. **Fit.** A rectangle square to the road in every lot, with an aspect up to `MaxAspect` (2.5), shrunk to fit the
   strip; one shorter than `MinSide` (6 m) is left out.
3. **Grow.** `GrowPasses` (2) times, every rectangle pushes its sides out until it meets the `Gap` (3 m) to a
   neighbour, the strip, `MaxSide` (45 m) or `MaxAspect`.
4. **Heights.** Between `MinHeight` and `MaxHeight` (70 and 300 m, from the ground), mostly low, scaled by the block's
   height.
5. **Place.** Every rectangle turns to the road where it stands. Where a bend brings its corners closer to the road
   than the strip allows, it moves out; one that comes within the gap of a tower already placed is left out.

The towers are rectangles of blipsblops' geometry (`OrientedRectangle`). `SkylineNode` only lays them out: it hands
them on as blocks (`BlocksChanged`) to a `BlocksNode`, which draws them as plain grey boxes
([blocks.md](../../../addons/blipsblops/geometry/docs/blocks.md)).

**Clear sight.** The near towers' roofs pass along the bottom of the screen, but never hide the highway. The camera
never turns, so how high a point shows on screen depends only on its height and depth, not on how far along the road
it is: everything under the plane through the camera and the bottom of the deck's near side shows below the highway.
`SightClearance` caps every near tower under that plane, `SightMargin` (1.5 m) lower, and up to `RoofJitter` (8 m) lower
still at random so the roofs that reach it do not line up. It holds for every place along the road the camera can be
while the tower is on screen, either way of travel, on any screen from square to `MaxAspect` (2.4) wide, and with the
camera anywhere between following the road's bends exactly and lagging behind them at the bike's top speed. For each,
it takes the near edge in the tower's own column on screen. A test films the drive the way the camera does and checks
that no roof ever shows above the near edge.

**Fog below.** The city's lights glow up through a fog under the road: a volumetric `FogVolume` (`UnderFogNode`)
drawn by `under_fog.gdshader`. It follows the point the camera looks at, `Offset` (70 m) beyond it, since the camera
looks down across the road that way. The shader works in world space, so the fog stays put as the box moves. The fog
starts at `fog_top` (5 m under the road), thickens over `fade` and further with depth (`thickening`), and drifting
noise breaks it into wisps (`noise`, `noise_size`, `wispiness`, `drift`). It glows: magenta (`glow_color`) and faint
just under its top, amber (`deep_glow_color`) and brighter `glow_depth` (90 m) down, at `glow_energy`. The towers
sink into it. An `UnderLight`, a directional light shining up on render layer 4 (`City`) alone, gives their faces a
glow from below; it lights neither the road nor the fog. The environment's volumetric fog reaches 240 m
(`volumetric_fog_length`), far enough down for it; a dark height fog (`fog_height` −30 m) fades what lies deeper.

**Direction.** A journey runs `Right` (along the spine, from its start) or `Left` (against it, from its end). All
traffic flows the same way, and the bike, the forks and their junctions, the gantries, the camera's lead and the motion
blur all follow it. The request brings it (`DriveRequestedEvent.Direction`, `Right` unless asked otherwise): a mission
sets it with its `right` argument ([missions.md](../../missions/docs/missions.md)), the start menu's button with its
`Direction`, and F6 drives `DrivingNode.StandaloneDirection`. `DriveStartedEvent` records it, so the same seed plays the
same drive only in the same direction.

The HUD is mirrored on a drive to the left, where the bike rides near the right edge and the road ahead is on the
left. For every drive `DrivingNode` raises `MirroredChanged(mirrored)` (true going left) before `Prepared`:
- The speedometer and the nav panel take each other's corners. Their roots pass it on to `Speed` and `Panel`, which
  are `MirroredPlacementNode`s (blipsblops `util/`): a control that, mirrored, mirrors the placement it is authored
  with, its horizontal anchors and offsets swapped and growing the other way. So each sits as far from its new edge as
  it is authored from its old one, and keeps its height. The nav takes the direction from the drive itself.
- The nav's lane arrows point left: `NavigationNode` hands its icons on mirrored (`NavIconsDto.Mirrored`), and each
  lane (`INavLaneEntry.ShowLane(correct, mirrored)`) flips its texture. The lanes keep their order, far fork first.
- The input instructions swap the keys and the stick for accelerating and braking: left accelerates and right brakes
  ([controls.md](../../controls/docs/controls.md#input-instructions)).

The countdown stays top centre and the input instructions stay top left. The hidden distance left stays bottom right;
when it comes back it takes a `MirroredPlacementNode` like the others.

**Traffic.** Every lane (on a road that splits, every track of lanes, [detours.md](detours.md)) is a formation of cars moving at that lane's speed (`LaneSpeeds`, from the slow lane, right
of the direction of travel, to the fast lane). Each lane's road is cut into slots of `SlotLength`; whether a slot holds
a car, and where in it, is hashed from the seed, the lane and the slot, so `TrafficPattern.Around` gives the formation
cars near the bike at any moment without storing anything. Cars come onto the road from those formations
`SpawnBehind` behind or `SpawnAhead` ahead of the bike, and leave it there; slower than the traffic, the bike is
overtaken by cars from behind. The road around the start is empty (`StartClearance`). Cars are `AnimatableBody3D`s:
they follow their path whatever touches them.

**Lane changes.** Once on the road a car is driven by `TrafficFlow`, so the line between two lanes is no safe place to
ride. Once a second (each car at its own moment) a car rolls `LaneChangeChance` to move to a lane beside it, picking a
side at random and trying the other if that one is full. It only goes when the stretch it needs there, x1 to x2, is
free: its own length, `MinGap` either side, and, on the side it drifts towards, as far as it gains on or falls behind
that lane's cars while it blends into the new lane's speed. Anything taking up room in the new lane or in its own counts (a car changing lane
takes up both), but only cars: the bike never stops a change, so a bike on the line gets pushed off it. The car moves
over in `LaneChangeTime`, much slower than the bike, turning slightly towards the lane it moves into, and ends at the
new lane's speed, so a lane still never runs into itself. It settles for at least a second before it rolls again. A
formation car whose place is taken when it comes near, or that already left the formation, is held back while its
formation is in the window, so no car appears mid-screen. Every roll is hashed from the seed, the car and the second,
so the same drive always gives the same traffic, but a car that leaves the window and comes back is no longer
guaranteed to be the same car in the same place.

**Traps.** Random changes alone leave the line between two lanes mostly safe, so the traffic watches it (`LineWatch`).
When the bike stays within `LineMargin` of one line, a timer starts; leaving the line, or moving to another, starts it
over. Once the bike has ridden the line for its delay, between `TrapDelayMin` and `TrapDelayMax` (hashed for every
stretch on a line), the trap is set: the first car beside the line that would be level with the bike while it covers
the line, assuming the bike keeps its speed, changes lane across it, if it has room. If no car will do, the trap waits
until one comes level. A bike that stays on the line gets another trap after a new delay. Traps come quickest when the
bike is much faster or slower than the lanes beside its line; ridden at about their speed, cars seldom come level with
it, and a trap can take a while.

**Bike.** A `CharacterBody3D` with a capsule lying along its front (−Z). It tops out at `MaxSpeed`, 98 m/s (about
353 km/h). Left and right accelerate or brake depending on the direction of travel: towards it accelerates, away from it brakes (down to a standstill; there is no reverse).
On a controller the right trigger accelerates and the left trigger brakes, whatever the direction of travel. The
triggers add to left and right, and together they never go past full throttle or full brake (`Bike.Throttle`).
Up and down turn the bike off the road's direction, up to `MaxSteerAngle`, at `SteerRate`; let go and it turns back
in line with the road, so it follows the spine through every bend. Its velocity is its speed along its heading, so
the velocity turns with the bike. The whole body turns, so its mesh and collision shape turn with it. Running into a
car or a wall slows it: `MoveAndSlide` slides it along what it hit, and after every move with a contact its speed
becomes the speed it actually made along its heading (`Bike.Collide`), never more than it had. Stuck behind a car it
keeps the car's speed, against a wall head-on it stops, and scraping along one it keeps the share along its heading.
Once free, it accelerates from there; it never jumps back to the speed it had before the contact.

**Lean.** The bike's body leans into its turns; its collision shape never does. `BikeNode` tells the scene how far the
rider turns it with `TurnChanged`, from −1 (fully to the rider's right) to 1 (fully to their left): its steer as a
share of `MaxSteerAngle`, seen from the saddle (`Bike.Turn`). `BikeLeanNode`, the `Lean` pivot under the bike in
`scenes/driving/bike.tscn`, follows that turn and the bike's `SpeedChanged`. It leans by the turn times `MaxLeanAngle` (25°),
times how far into the speed window the bike goes: upright at `StartSpeed` (20 km/h) or slower, a full lean at
`FullSpeed` (200 km/h) or faster, linear in between (`BikeLean.Target`). It eases there at `LeanRate` (120°/s), so
braking hard or hitting something straightens it smoothly (`BikeLean.Step`). The four are exported on `Lean`, for the
designer to tune. The pivot sits on the road, so the bike rolls about where it touches it; move `Lean` up to roll it
about a higher point. The bike's meshes are under it; the collision shape, trail, headlight and smoke are not. Put
`Headlight` under `Lean` too if the lens should lean with the body.

**Light trail.** The bike's tail light leaves a red streak on the road behind it, after _Akira_. `BikeTrailNode` sits
at the tail light, as a child of the bike, and every time the bike moves it records where it is itself in a
`LightTrail`: the light's positions over the last `Lifetime` (0.35 s), a point every `MinSpacing` (0.3 m), the newest
always where the light is now. It draws them in world space as a flat ribbon at the light's height that narrows and
fades out with age, so the faster the bike, the longer the streak, and a bike that stands still leaves none. A jump
further than `MaxGap` (10 m) between two moves, such as the bike being placed at the start, starts a new trail
rather than drawing a line there. It glows: its material emits its colour at `Glow` (6, brighter than the screen
shows), which the scene's glow blooms into a halo, and a small red light at the tail light washes the road and the
fog around the bike. It is presentation only: nothing collides with it.

**Headlights.** The bike and cars carry native `SpotLight3D` beams and emissive box lenses, editable in their scenes.
Hide a beam or lens to switch it off independently. The bike's `Headlight/Beam` is tilted down 6°, with warm colour
`(1, 0.92, 0.8)`, energy 30, range 40 m, angle 25°, fog energy 2 and shadows enabled. Its projector is a scene-owned
radial `GradientTexture2D`, white through radius 0.4 and fading to black at radius 1. The bike's single lens emits
the same warm colour at energy 6, so the scene's glow blooms it; the trail serves as its tail light.

Every bike body mesh, including hidden alternatives and their children, uses only render layer 3 (`Player`, mask `4`).
The lens and trail use that layer too. The beam's `shadow_caster_mask` is `1048571` (all 20 render layers except
`Player`), so the bike cannot block its own beam, while traffic and world geometry still cast shadows in it.
Its illumination mask stays at the default, and the body meshes still cast shadows from other lights whose shadow
masks include `Player`. Keep replacement bike meshes on `Player` alone; adding layer 1 would let them block the beam again.

A beam without shadows is cheap in Forward+, as it only costs for the pixels it lights, so keep its range and
angle tight. Lighting the fog costs more, and a shadow most, since the vehicles move and every shadowed beam redraws
them each frame. Only the bike's beam lights the fog and casts shadows; a car's beam does neither. Car scenes carry
authored spot lights and four independently editable emissive lens meshes. With
the default traffic, about 20 cars are on the road and 4 to 8 on screen, each one light. The road is wet
(`RoadRoughness` on `HighwayNode`), so beams and lenses shine off it.

**Car paint.** Under the dim blue night light a plain car turns the navy of the road, so the cars' paint glows a
little in its own colour (emission energy 0.3 in the car scene's paint material), the way the bike's does: a car keeps its colour whatever
lights it, and its headlights and the others' add on top. Kept well below 1, so the scene's glow does not blur it.
For more, the scene has a `CarLight`: a directional light, without shadows or fog, that lights only the cars, because
its cull mask holds only render layer 2 (`Cars`), which the car bodies are on as well as layer 1 (the Body mesh's Layers in `traffic_car.tscn`). It lights the cars like a studio light and leaves the road dark. It is off: make it visible to see
the effect, and tune its energy, colour and angle like any light.

**Night.** The drive is set late at night: a near-black sky, dim blue moonlight (`Moon`), low blue ambient light,
thin dark depth fog that thickens below the road, a light volumetric fog the tail light scatters in, and glow on
anything emitting above an HDR value of 1. All of it is on the scene's `Environment` and `Moon`; the volumetric fog needs the Forward+ renderer.

**Camera.** Hangs `CameraHeight` above the road and `CameraBack` to its side, and never turns. It leads the bike in
the direction of travel so the bike sits `EdgeMargin` (25%) of the screen's width from the edge behind it: the left
edge when travelling right, the right edge when travelling left. Along the road it follows the bike exactly; up and
down the screen it follows the road smoothly, halfway between the bike and the middle of the screen. Where the road
splits within that, it takes the middle of both branches. It stays between them, whichever lanes the bike is in, until
the bike is past the nose, where the walls keep it on its branch for good. Only then does it ease onto that branch,
over `ForkRelease` (40 m) and without a step. A bike that changes branch at the last moment never leaves the camera
following the other one.

**Speedometer.** The bike's speed sits in the bottom-left corner of the screen (bottom right on a drive to the left,
see *Direction*), in km/h or mph (`Unit`). The bike
tells it its speed after every move (`SpeedChanged`), and the readout (`SpeedReadout`) follows it, but never changes
faster than `SlewRate` (60 m/s², about 216 km/h a second). That is faster than the bike accelerates or brakes, so
ordinary riding shows as it happens; only a sudden change is seen moving: running into a car, the number plummets to
the bike's new speed over a fraction of a second rather than snapping to it. It shows whole numbers. The font is not
monospaced, so the number (`SpeedReadout.Value`) and the unit (`SpeedUnit.Suffix`) are separate labels: the number is
right-aligned in a fixed width that fits three digits, so the unit keeps its place as the number changes. It is
presentation only: the bike's speed is the bike's, whatever the readout shows.

**Motion blur.** At speed the view streaks along the road. Below `StartSpeed` (150 km/h) it is sharp; from there the
blur builds up linearly until it is at `MaxStrength` at `FullSpeed` (350 km/h, just under the bike's 353 km/h top
speed), and stays there above it (`MotionBlurSettings`). Speed is normalised to 0 → 1 inside the window and clamped
outside it; a window with no width is a step at its start. Like the speedometer, it follows the bike's speed with its
own `SpeedReadout`, which changes no faster than `SlewRate` (60 m/s² by default, the speedometer's): ordinary riding is
followed as it happens, while running into a car eases the blur out over a fraction of a second instead of cutting
it. `MaxStrength` is how long the streak is at full blur, as a share of the screen's width (0.03 by default).
It is a screen-space pass: a full-screen rectangle on a `CanvasLayer` at layer −1 runs `motion_blur.gdshader`. The
streak has a direction: the camera tells the blur, with every placement (`Framed`), which way the road and everything
on it move across the screen (`flow`), worked out from how the camera itself moved, so it follows the road's slope and
flips with the direction of travel. Every pixel averages `samples` (12) taps from itself back along `flow`, each weighing
less the further back (`falloff`, 1: linear), so a car or a lane line keeps a sharp leading edge and leaves a tail
fading out behind it, where it came from. The player stays sharp: the bike's mesh, its trail ribbon and its headlight
lenses are on render layer 3 (`Player`) only, and a second camera (`MotionBlurMaskNode`, a `SubViewport` framed like the
driving camera through `Framed`) draws only that layer, unshaded, at half resolution onto a transparent background. Where
that mask is set the pixel is left sharp, and taps that land on it are left out, so the bike's colour never smears into
the road. Its glow halo, which the environment adds around it, still blurs, and a car passing in front of the bike
would be left sharp where the bike is behind it. The HUD, drawn on higher layers, stays sharp. The rectangle is hidden
and the mask stops drawing while the strength is 0, so neither costs anything below the window. What the mask costs
while blurring (one more camera, unshaded, without the environment) is worth checking in the profiler.

**Engine sound.** Only the player's bike makes a sound; the traffic is silent. The sound is the bungee addon's
`BungeeEngineAudio` (`addons/bungee/`), which plays a sound bank by a normalised engine speed: 0 is idle, 1 the
redline. The arcade bike has no engine, so the sound has its own rev model, `EngineRevs`, which the bike never feels:
the driving does not change with it, and tuning it never changes the driving. `EngineSoundNode` follows the bike's
speed (`SpeedChanged`) and the rider's throttle (`ThrottleChanged`: −1 full brake to 1 full throttle, towards the
direction of travel), steps the revs every physics tick and hands Bungee where it revs, how hard it pulls, the speed in
km/h, the gear and whether it is shifting (`LiveInputsChanged`, connected to `update_live_inputs`). With the clutch out
the road sets the engine speed: `speed / gear speed × RedlineRpm`, where the gear speed is the road speed at the redline
in that gear, from `FirstGearSpeed` (130 km/h) to `TopGearSpeed` (360 km/h), spaced evenly by ratio over `GearCount` (6)
gears. The gearbox shifts by itself: up once the road turns the engine past `ShiftUpRpm` (12000), down once it lets it
fall under `ShiftDownRpm` (6500). `ShiftDownRpm` is held to at most 95% of `ShiftUpRpm` divided by one gear step, so
the gears never hunt. A shift takes `ShiftTime` (0.12 s) with the throttle cut and no other shift starting: the revs drop to the higher
gear, or blip up to the lower one, and Bungee plays its shift sound when the gear changes. The engine speed follows any
jump no faster than `RevRise` (30000 rpm/s) and `RevFall` (20000 rpm/s), so running into a car the revs plummet and the
gearbox steps down one gear per shift. Between `IdleRpm` (1500) and `RedlineRpm` (13000) the engine never leaves; in
first gear near a standstill the clutch slips, and the throttle revs it up to `LaunchRpm` (7000). The load is the open
throttle, and none while shifting, braking or rolling, which Bungee plays as the overrun. At the bike's top speed top
gear sits at about 0.98 of the way to the redline, so Bungee's limiter sound fades in. The engine is started
(`Started`, connected to `start_engine`) when the bike's first speed arrives, without Bungee's start-up rev kick, since
the bike is already riding. Through the arrival the engine keeps its last note as the simulation slows to a pause, until
the scene is freed. Bungee shifts only up to its own 6 gears, and its transmission whine is full at 250 km/h, so it
stops rising above that; neither limit can be changed from outside the addon. The revs are presentation only: there is
no event or telemetry for them.

**Skid.** Braking makes the bike's rear tyre skid: it screeches and smokes, the more the faster the bike goes.
`SkidNode` follows the bike's speed and throttle and works out the skid, from 0 to 1, with `SkidSettings`: the brake
(the throttle below 0) times how far the speed is into a window, from nothing at `StartSpeed` (10 km/h) to the full
brake at `FullSpeed` (250 km/h), linear in between. It hands it on with `SkidChanged` whenever it changes. The sound is
Bungee's own skid loop (`addons/bungee/sounds/Effects/skid/`), mixed into the engine's stream. Bungee pitches it up
with the speed and fades it in and out, but it skids only for a handbrake, wheelspin or a locked wheel, never for
ordinary braking. So `EngineSoundNode` passes the skid (`OnSkidChanged`, `SkidChanged`) to `BikeEngineAudio.update_skid`,
a small subclass of `BungeeEngineAudio` in `bike_engine_audio.gd` that sets it as Bungee's `handbrake`. Bungee fades
the handbrake skid out itself below about 18 km/h. The smoke is `BurnoutSmokeNode`, a `GPUParticles3D` at the rear tyre
that builds its own puffs: white spheres that leave backwards and a little up, rise, swell to `Growth` times their size
and fade out over `PuffLifetime`. Up to `MaxPuffs` are alive at a full skid, a share of them at a lighter one
(`amount_ratio`), and none while the bike does not skid. The puffs are left in world space, so they stay where the bike
was, carrying only `Carry` of its speed. The skid, like the revs, is presentation only: the bike never feels it, and
there is no event or telemetry for it.

## Input

The project registers four actions, each on WASD, the arrow keys and the left stick (deadzone 0.2): `Up`, `Down`,
`Left` and `Right`. Two more are on the controller's triggers only (deadzone 0.2): `Accelerate` (right trigger) and
`Brake` (left trigger). The bungee addon's `gastrigger` and `braketrigger` are on the triggers too, but also on W and
S, which steer the bike; the driving scene does not read them.

### Debug skip

For testing, in debug builds only, `debug_skip` (Tab, the controller's Back) ends the drive at once, as if the bike had
reached the target. `DriveSkipNode` (`nodes/`) tells the clock that the bike is there, the way the bike's `Moved`
would, so everything after an arrival happens as usual:

- The clock completes the race, stops and publishes `DriveFinishedEvent` with the time actually taken. To try a missed
  deadline, wait until the countdown reads `0:00.000`: the drive fails, and the skip does nothing any more.
- The arrival slows the drive, fades out and goes back to where the drive came from: the city map for a mission,
  where the player is moved to its destination and the story goes on knowing the outcome, or the start menu.
- It works once per drive, and not after the bike has arrived on its own or the time ran out (it hears
  `DriveTimeExpiredEvent` on the bus). `DriveSkippedEvent(Path, Target)` marks it
  in telemetry, just before the finish.

In a release build it does nothing. The dialog has its own skip ([dialog-view.md](../../dialog/docs/dialog-view.md#debug-skip)).

## Tuning

The highway, its splits and junctions ([detours.md](detours.md#tuning)), bike, camera and arrival are in
`content/driving/driving.tres` (`DrivingResource`); the arrival's
`RunOut`, `SlowDownTime`, `HoldTime` and `FadeTime` under *Arrival*. A drive's distance and forks are on the start menu's
**Driving** button (`Distance`, `Forks`), on the city map's `MissionNode` likewise, and for F6 on the `Driving` root
(`StandaloneDistance`, `StandaloneForks`, `StandaloneTimeLimit` in seconds to try the countdown, 0 for none, and
`StandaloneSeed` to replay a drive, 0 for a fresh one). The countdown's top margin is on `DriveClock/Time` in
`scenes/drive_clock.tscn`, its font and colours on each label under it, and the widths of `Minutes`, `Seconds` and
`Milliseconds` are their `custom_minimum_size`. The distance left's `Unit` is
on the `RemainingDistance` instance in `driving.tscn`, its font, colours and corner margin on
`RemainingDistance/Remaining` in `scenes/remaining_distance.tscn`. The nav display's `Unit` is on the
`Navigation` root of `scenes/navigation.tscn`; its panel's size, margin (for the bottom-right corner; the bottom-left
one mirrors it) and look on `Panel`, the icons' spacing and
entry scenes (`Lane`, `Finish`) on `Panel/Layout/Icons`, a lane's textures (`CorrectTexture`, `WrongTexture`) and size
(`custom_minimum_size`) on the root of `scenes/nav_lane.tscn`, the finish's texture and size on the root of
`scenes/nav_finish.tscn`, and the distance's font on
`Panel/Layout/Distance`. How long and how far it reroutes after a wrong fork (`RerouteSeconds`, `RerouteDistance`) is
under *Rerouting* on the `Navigation` root. The progress indicator is `scenes/nav_rerouting.tscn`: change it there; its
placeholder spinner's `Radius`, `Thickness`, `Sweep`, `TurnsPerSecond` and `Color` are on its `Spinner`. The icons are `content/driving/nav/*.svg`. Where the arrival goes next is `NextScene` on the
`Arrival` instance.
Traffic settings are in `content/driving/traffic.tres` (`TrafficResource`), assigned to
`CarSpawner.Settings`. Lengths are in metres, speeds in metres per second, angles in degrees.
Traffic's `LaneChangeChance` is a chance per car per second (0.05 by default), and `LaneChangeTime`
the seconds a car takes to move over one lane (3 by default; the bike crosses one in about half a second).
`LineMargin` (0.6 m) is how close to a line the bike counts as riding it, and
`TrapDelayMin`/`TrapDelayMax` (3 and 5 s) how long it rides one before a trap is set.

`CarSpawner.CarTypes` lists the car types the traffic is made of: each a `CarTypeResource` with a car `Scene` and a
`Weight`, its share of the traffic relative to the others. The driving scene has `scenes/driving/traffic_car.tscn` and
`scenes/driving/traffic_car2.tscn`, weight 1 each. A car's type is picked from its id and the drive's traffic seed
(`TrafficCarMix`), so it keeps its type while it exists and a formation always gets the same cars. Each scene root's
`Bounds` shares its collision box; the largest X/Y/Z of all types supplies traffic width/height/length when the drive is
prepared, so every car gets the room the largest type needs.
See [Editing traffic cars](traffic-cars.md) for geometry, collision, paint and lamp editing, and for adding a car type.
`CarSpawner.CarColors` holds the palette. Selection preserves
`(ulong)(slot * 7919 + lane * 104729) % palette.Length`, with white for an empty palette.
Painting duplicates each designated mesh's materials per instance, preserving their other properties.
Traffic resources emit `Changed` from every exported setter and convert to an immutable settings
snapshot at preparation; edits apply on the next preparation.

Road, wall, line, deck and trim colours, `TrimGlow` and `RoadRoughness` (0.35) are on `HighwayNode`; `DeckDepth`
and `TrimHeight` on the `DrivingResource`.
How often the gantries stand is in `content/driving/gantries.tres` (`GantryResource`); the gantry itself, its signs
and trusses are prefabs in `scenes/gantry/` ([gantries.md](gantries.md#editing)).
The skyline's layout is in `content/driving/skyline.tres` (`SkylineResource`): *Blocks*, *Bands*, *Sight* (with
`WidestScreen`) and *Towers* as above. For more towers lower `MinLot` and `MaxLot`; for taller ones raise
`MaxHeight`. How the towers look is on `Skyline/Blocks` in `scenes/skyline.tscn`: its `Material` (plain grey), its
render `Layers` (1 and 4, `City`) and its `ChunkSize` (400 m drawn in one go).
The fog's look is on the material of `scenes/under_fog.tscn` (the shader parameters above), its box's `Size` and
height on the `UnderFog` node, and how far it keeps from the camera's focus in its `Offset`. If the fog looks blocky,
lower the environment's `volumetric_fog_length` or raise the project's
`rendering/environment/volumetric_fog/volume_depth`. The glow on the towers is `UnderLight`'s colour and energy.

the trail's colour, glow, width, lifetime and spacing are on `BikeTrailNode`.
The speedometer's `Unit` (km/h or mph) and `SlewRate` are on the `Speedometer` instance in `driving.tscn`; its corner
margin on `Speedometer/Speed` in `scenes/speedometer.tscn` (set it for the bottom-left corner; the bottom-right one
mirrors it), its font and colours on `Speed/Value` and `Speed/Unit`, and
the number's width on `Speed/Value`'s `custom_minimum_size`.
The engine's revs and gearbox (*Revs*, *Gears* and *Shifting*, gear speeds in km/h) are on the `EngineSound` instance
in `driving.tscn`. What it sounds like is on `EngineSound/Audio` in `scenes/engine_sound.tscn`: the sound bank (BaseCar,
the only one shipped), its pitch, the shift, whine, turbo and backfire sounds, reverb and 3D audio. Keep its *Live
Input Mode* on External. The addon's own documentation is in `addons/bungee/README.md`.
The skid's speed window (`StartSpeed`, `FullSpeed`, in km/h) is on the `Skid` node in `driving.tscn`. The skid sound's
level and pitch (`skid_volume`, `skid_pitch_low_speed`, `skid_pitch_high_speed`, under *Tires - Skid Sound*) are on
`EngineSound/Audio`. The smoke's look (`Color`, `Glow`, `Radius`, `Growth`) and puffs (`PuffLifetime`, `MaxPuffs`,
`PuffSpeed`, `PuffSpread`, `Rise`, `Carry`) are on `Bike/Smoke`. They are read when the scene starts.
The motion blur's window, `StartSpeed` and `FullSpeed` (in km/h), `MaxStrength` and `SlewRate` are on the `MotionBlur` instance
in `driving.tscn`; the streak's `falloff` and `samples` (more is smoother and heavier) on the material of
`MotionBlur/Screen` in `scenes/motion_blur.tscn`; the mask's `Layers` (what is kept sharp) and `Resolution` on
`MotionBlur/Mask`. The bike stays sharp on render layer 3 (`Player`) only: `Layers = 4` on every body and lens mesh,
and `RenderLayers = 4` on `BikeTrailNode`.

Car headlights and tail lights are native light and mesh nodes in `traffic_car.tscn`;
see [Editing traffic cars](traffic-cars.md) for their independent placements, geometry and emission.
Hide individual nodes to switch them off. Car lights no longer read `traffic_headlights.tres`.

The bike's headlight is authored in `scenes/driving/bike.tscn`. Move the `Headlight` mount to place both beam and lens;
it remains a direct child of `Bike`, so the body leans independently. Tune `Headlight/Beam`'s rotation, colour,
energy, range, angle, fog energy and shadows in the Inspector. The spot angle runs from the beam's centre to its edge.
Open its **Light > Projector** resource to edit the radial gradient's size, fill and colour stops.
Tune `Headlight/Lens`'s position and BoxMesh size, and the mesh material's albedo, emission colour and energy.
The lens defaults to size `(0.3, 0.15, 0.15)`, local position `(0, 0, −0.075)`, with shadow casting disabled.
Hide either child to switch it off. Keep the beam's shadow caster mask excluding `Player`, and its illumination
mask at the default. No headlight children are generated at runtime; `HeadlightNode` and `bike_headlight.tres`
remain legacy resources and no longer control the bike.

## Scene hookup

`scenes/driving/driving.tscn` is wired as follows; a new driving scene needs the same:

1. Root `Driving` (`Node3D`, `DrivingNode.cs`) with `Settings` set to a `DrivingResource`.
2. Children `Highway` (`Node3D`, `HighwayNode.cs`), `Traffic` (`Node3D`, `TrafficNode.cs`) and
   `CarSpawner` (`Node3D`, `CarSpawnerNode.cs`), at the origin. Add a `CarTypeResource` to
   `CarSpawner.CarTypes` per car type (`Scene` `scenes/driving/traffic_car.tscn`, `Weight` 1, and so on) and assign `CarSpawner.Settings` to `content/driving/traffic.tres`.
3. Child `Bike` (`CharacterBody3D`, `BikeNode.cs`) with a capsule `CollisionShape3D` and a mesh, both turned to lie
   along −Z and lifted by the capsule's radius. All body meshes, including hidden alternatives and descendants,
   use render layer 3 (`Player`) only, mask `4`, as do the trail (`RenderLayers`) and the headlight lens (`Layers`).
4. Under `Bike`, a child `Trail` (`Node3D`, `BikeTrailNode.cs`) at the tail light, currently position
   `(0, 0.9254923, 1.4483176)`, with a hidden child `Light` (`OmniLight3D`, red, range 4 m).
   Also under `Bike`, a script-free `Headlight` (`Node3D`) at position `(0, 0.82957023, −1.1904905)`.
   Its children are native `Beam` (`SpotLight3D`) and `Lens` (`MeshInstance3D`), configured as described above.
   Keep this mount outside `Lean` to retain its current movement.
5. Child `Camera` (`Camera3D`, `DrivingCameraNode.cs`), `current` on.
6. Child `Speedometer`, an instance of `scenes/speedometer.tscn`: a `CanvasLayer` (`SpeedometerNode.cs`) with an
   `HBoxContainer` `Speed` (`MirroredPlacementNode.cs`) anchored to the bottom-left corner, holding the `Label`s
   `Value` (right-aligned, fixed minimum width) and `Unit`; its `ValueChanged` is connected to `Speed/Value.set_text`,
   its `UnitChanged` to `Speed/Unit.set_text` and its `MirroredChanged` to `Speed.OnMirroredChanged` inside the scene.
7. Children `Moon` (`DirectionalLight3D`) and `Environment` (`WorldEnvironment`) with the night settings above: glow
   and fog on. Also `CarLight` (`DirectionalLight3D`), hidden, with `light_cull_mask` only layer 2 (`Cars`), no
   shadow, `light_volumetric_fog_energy` 0, and `sky_mode` Light Only, so it draws no sun in the sky.
8. Connect `Driving.Prepared(drive)` → `Highway.OnPrepared`, `Bike.OnPrepared`, `CarSpawner.OnPrepared` and
   `Camera.OnPrepared`.
9. Connect `CarSpawner.TrafficConfigured(configuration)` → `Traffic.OnConfigured`.
10. Connect `Traffic.TrafficFrame(frame)` → `CarSpawner.OnTrafficFrame`.
11. Connect `Bike.Moved(position, distance)` → `Traffic.OnBikeMoved`, `Camera.OnBikeMoved` and `Bike/Trail.OnBikeMoved`.
12. Connect `Bike.SpeedChanged(speed)` → `Speedometer.OnBikeSpeedChanged`, and `Driving.MirroredChanged(mirrored)` →
    `Speedometer.OnMirroredChanged` and `InputInstructions.OnMirroredChanged`.
13. Child `MotionBlur`, an instance of `scenes/motion_blur.tscn`: a `CanvasLayer` (`MotionBlurNode.cs`) on layer −1
    with a full-rect `ColorRect` `Screen` (`MotionBlurScreenNode.cs`, mouse filter Ignore, a `ShaderMaterial` with
    `motion_blur.gdshader`) and a `SubViewport` `Mask` (`MotionBlurMaskNode.cs`). Inside the scene, `MotionBlur`'s
    `StrengthChanged` is connected to `Screen.OnStrengthChanged` and `Mask.OnStrengthChanged`, `FlowChanged` to
    `Screen.OnFlowChanged`, `MaskFramed` to `Mask.OnFramed`, and `Mask.MaskChanged` to `Screen.OnMaskChanged`.
14. Connect `Bike.SpeedChanged(speed)` → `MotionBlur.OnBikeSpeedChanged` and
    `Camera.Framed(transform, fieldOfView, flow)` → `MotionBlur.OnCameraFramed`.
15. Child `Skyline`, an instance of `scenes/skyline.tscn`: a `Node3D` (`SkylineNode.cs`) at the origin with `Settings`
    set to `content/driving/skyline.tres`, and under it `Blocks` (`BlocksNode.cs`) with a grey `StandardMaterial3D`,
    `Layers` 1 and 4 and `ChunkSize` 400. Inside the scene, `Skyline.BlocksChanged` is connected to
    `Blocks.OnBlocks`. Connect `Driving.Prepared(drive)` → `Skyline.OnPrepared`.
16. Child `UnderFog`, an instance of `scenes/under_fog.tscn`: a `FogVolume` (`UnderFogNode.cs`) 65 m below the road,
    `Size` (460, 120, 340), with a `ShaderMaterial` running `under_fog.gdshader` and a seamless `NoiseTexture3D` as its
    `noise`. Connect `Camera.Framed(transform, fieldOfView, flow)` → `UnderFog.OnCameraFramed`.
17. Child `UnderLight` (`DirectionalLight3D`) shining up and away from the camera (turned 60° about X), with
    `light_cull_mask` only layer 4 (`City`), no shadow, `light_volumetric_fog_energy` 0 and `sky_mode` Light Only.
    The environment's `volumetric_fog_length` reaches the fog (240 m), and its height fog is on.
18. Child `RemainingDistance`, an instance of `scenes/remaining_distance.tscn`: a `CanvasLayer`
    (`RemainingDistanceNode.cs`) with a `Label` `Remaining` anchored to the bottom-right corner, right-aligned, its
    `TextChanged` connected to `Remaining.set_text` inside the scene. Its `visible` is off for now (see *Distance left*);
    keep its connections.
    Child `Navigation`, an instance of `scenes/navigation.tscn`: a `CanvasLayer` (`NavigationNode.cs`) with a
    `PanelContainer` `Panel` (`MirroredPlacementNode.cs`) anchored to the bottom-right corner, holding a `VBoxContainer` `Layout` with a
    `VBoxContainer` `Icons` (`NavIconsNode.cs`, vertical size flags Expand and Fill, alignment Center, `Lane` set to
    `scenes/nav_lane.tscn` and `Finish` to `scenes/nav_finish.tscn`) above a `Label`
    `Distance`, and, over `Layout` in the same panel, `Rerouting`, an instance of `scenes/nav_rerouting.tscn` (a
    `CenterContainer`, mouse filter Ignore, hidden, holding the `Spinner`, `NavSpinnerNode.cs`). Inside the scene,
    `Navigation.DistanceChanged` is connected to `Distance.set_text`, `Navigation.IconsChanged` to
    `Icons.OnIconsChanged`, `Navigation.ReroutingChanged` to `Panel/Rerouting.set_visible` and
    `Navigation.GuidanceVisibilityChanged` to `Panel/Layout.set_visible` and `Navigation.MirroredChanged` to
    `Panel.OnMirroredChanged`. Connect `Driving.Prepared(drive)` → `Navigation.OnPrepared`,
    `Driving.RouteChanged(drive)` → `Navigation.OnRouteChanged` and `Bike.Moved(position, distance)` →
    `Navigation.OnBikeMoved`.
19. Child `Arrival`, an instance of `scenes/arrival.tscn`: a `CanvasLayer` on layer 10 (`ArrivalNode.cs`) with a
    full-rect black `ColorRect` `Fade` (`ScreenFadeNode.cs`, mouse filter Ignore, hidden). Inside the scene,
    `Arrival.FadeChanged` is connected to `Fade.OnFadeChanged`. It publishes on the bus, which finds it itself.
20. Connect `Driving.Prepared(drive)` → `RemainingDistance.OnPrepared` and `Arrival.OnPrepared`, and
    `Bike.Moved(position, distance)` → `RemainingDistance.OnBikeMoved`. The arrival does not watch the bike: the clock
    decides the race (step 20's `DriveClock`, below).
    Child `DriveClock`, an instance of `scenes/drive_clock.tscn`: a hidden `CanvasLayer` (`DriveClockNode.cs`) with an
    `HBoxContainer` `Time` anchored to the top centre, centred, holding the `Label`s `Minutes`, `Colon` (`:`),
    `Seconds`, `Dot` (`.`) and `Milliseconds`, the three numbers each with a fixed minimum width; its
    `MinutesChanged`, `SecondsChanged` and `MillisecondsChanged` are connected to their labels' `set_text` inside the
    scene. Connect `Driving.Prepared(drive)` → `DriveClock.OnPrepared`, `Driving.RouteChanged(drive)` →
    `DriveClock.OnRouteChanged` and `Bike.Moved(position, distance)` → `DriveClock.OnBikeMoved`. It publishes on the
    bus, which finds it itself.
    Child `DriveResult`, an instance of `scenes/drive_result.tscn`: a `CanvasLayer` on layer 9 (`DriveResultNode.cs`),
    under the arrival's fade and over the HUD. It holds a full-rect `Label` `Completed` ("COMPLETED", font size 128,
    centred, mouse filter Ignore, hidden) and a full-rect `Control` `Failure` (hidden) with a dim `ColorRect` `Dim` and
    a `CenterContainer` `Center` holding a `VBoxContainer` `Dialog`: a `Label` `Title` ("FAILURE", font size 128) and
    the `Button`s `Restart` and `Exit` ("Exit to main menu"). Inside the scene, `DriveResult.CompletedVisibilityChanged`
    is connected to `Completed.set_visible`, `DriveResult.FailureVisibilityChanged` to `Failure.set_visible`,
    `DriveResult.FailureOpened` to `Restart.grab_focus`, and the buttons' `pressed` to `DriveResult.Restart` and
    `DriveResult.ExitToStartMenu`. It is a bus participant.
    Connect `Driving.Prepared(drive)` → `DriveResult.OnPrepared`, `DriveClock.Completed(generation)` →
    `Arrival.OnCompleted` and `DriveResult.OnCompleted`, and `DriveClock.Failed(generation)` → `Arrival.OnFailed` and
    `DriveResult.OnFailed`.
    Child `MissionOutcome` (`Node`, `src/missions/nodes/MissionOutcomeNode.cs`): it hears the clock's
    `DriveFinishedEvent` and tells a mission's story whether the deadline was met
    ([missions.md](../../missions/docs/missions.md#the-outcome)). A bus participant; no connections.
21. Child `EngineSound`, an instance of `scenes/engine_sound.tscn`: a `Node` (`EngineSoundNode.cs`) with a child
    `Audio` (`Node3D`, `src/driving/nodes/bike_engine_audio.gd`, which extends the bungee addon's
    `bungee_engine_audio.gd`), its *Live Input Mode* External. Inside the scene, `EngineSound.LiveInputsChanged` is
    connected to `Audio.update_live_inputs`, `EngineSound.Started` to `Audio.start_engine` and
    `EngineSound.SkidChanged` to `Audio.update_skid`.
22. Connect `Bike.SpeedChanged(speed)` → `EngineSound.OnBikeSpeedChanged` and
    `Bike.ThrottleChanged(throttle)` → `EngineSound.OnBikeThrottleChanged`.
23. Child `Skid` (`Node`, `SkidNode.cs`). Under `Bike`, a child `Smoke` (`GPUParticles3D`, `BurnoutSmokeNode.cs`) at
    the rear tyre on the road: position `(0, 0.15, 1.1)`, `emitting` off. Connect `Bike.SpeedChanged(speed)` →
    `Skid.OnBikeSpeedChanged`, `Bike.ThrottleChanged(throttle)` → `Skid.OnBikeThrottleChanged`, and
    `Skid.SkidChanged(amount)` → `Bike/Smoke.OnSkidChanged` and `EngineSound.OnSkidChanged`.
24. Child `Gantries` (`Node3D`, `GantriesNode.cs`) at the origin, with `Settings` set to
    `content/driving/gantries.tres`, `GantryScene` to `scenes/gantry/gantry.tscn` and `Signs` to the sign scenes.
    Connect `Driving.Prepared(drive)` → `Gantries.OnPrepared` ([gantries.md](gantries.md#scene-hookup)).
25. The detour hookup: `Driving.RouteChanged` and `Bike.Moved` → `Driving.OnBikeMoved` connected as
    [detours.md](detours.md#scene-hookup) says.
26. For the debug skip, child `DriveSkip` (`Node`, `DriveSkipNode.cs`), a bus participant. Connect
    `Driving.Prepared(drive)` → `DriveSkip.OnPrepared`, `Driving.RouteChanged(drive)` → `DriveSkip.OnRouteChanged`,
    `Bike.Moved(position, distance)` → `DriveSkip.OnBikeMoved`, and `DriveSkip.Arrived(position, distance)` →
    `DriveClock.OnBikeMoved` ([Debug skip](#debug-skip)). It is a bus participant too, to hear the time run out.
27. The scene that opens the drive asks for it: in `scenes/start_menu.tscn`, `DevTools/Driving` is a `Button`
    with `DriveButtonNode.cs`, **Scene** `scenes/driving/driving.tscn` and **Distance** 3000.

The spawner constructs a `TrafficRoad` from the prepared drive and its own traffic snapshot,
then sends both with a generation identifier to the simulator; on `RouteChanged` it sends the road built on with the
same generation and a newer revision, and the simulator keeps its cars. `TrafficNode` owns movement,
lane changes and traps and publishes complete immutable snapshots of car identifiers and world transforms.
The spawner reconciles each snapshot: instantiate new cars, move existing cars, and retire absent cars.

Every preparation clears existing cars and advances the generation. Old frames, duplicate or out-of-order
frames, and old configurations are ignored. Missing scenes, incorrect roots, missing bounds or nonpositive/
nonfinite dimensions produce configuration warnings and disable spawning; the disabled configuration
also stops the simulator. All these scene connections may be deferred, the remaining distance's, the clock's, the arrival's and
the engine sound's and the skid's too. The trail needs no
`Prepared`: it follows its own position and restarts when the bike is placed at the start.

## Later

- The spine from the route on the city map; the drive as a step of the loop.
- Splits and detours from the route on the city map (`Drive.Generate` with a `RoutePlan`), instead of an even spread.
- Signs on the gantries before a split that point the way.
- Crashes: falling off the bike when it runs into something too hard.
- Leaning, as presentation only.
