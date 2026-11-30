# Trailer shots

A scene for staging the trailer's close-ups: the bike frozen in traffic with its light trail behind it, seen from any
camera angle, and rendered to PNG. It is built from the game's own parts (the highway, skyline, gantries, fog, motion
blur, the bike with its trail and lean, and the traffic cars), fed through the same inputs the driving scene uses.
Nothing in the game changes for it.

Open `scenes/trailer/shot.tscn`. The example shot is `content/trailer/close_up.tres`.

## Workflow

1. **Stage it in the editor.** Select the root, `Shot`, and edit its `Shot` resource. The editor shows the road, the
   cars, and the bike at the hero point, leaning about as it will. The bike's ride shows as a red line. Every change
   restages at once.
2. **Frame it.** The hero point, where the bike is frozen, is always the world origin, and the road heads along the
   journey's course there: +X when riding right. Cameras placed around the origin stay on the action however the road
   bends. Tick a camera's **Preview** to look through it.
3. **Run it** (F6). Now the real highway, skyline, gantries, fog, glow, motion blur and light trail show. The bike rides
   its route for a moment, laying the trail and leaning exactly as the game would, then freezes. The output prints
   when it has settled.
4. **Capture it.**
   - **Page Down** and **Page Up** pick the shot.
   - **F12** captures the shot shown: one image for a still, a numbered image for every frame of a move.
   - **Shift+F12** captures every shot.

   Images are rendered at the reel's `Resolution` (3840×2160) whatever the window's size. They are saved under
   `OutputFolder` (`user://shots`, the game's data folder), and every file's full path is printed.

To render without touching the keyboard, run the scene from the command line. It captures as soon as the bike has
settled, then quits:

```sh
godot --path . scenes/trailer/shot.tscn -- --capture-all
godot --path . scenes/trailer/shot.tscn -- --shot=LowSide --shot=Orbit
```

Add `--stay` to keep the scene open after the batch. Rendering needs a real renderer, so not `--headless`.

## The shot (`ShotResource`)

Save one resource per shot, and swap it on `Shot` to restage. Lengths are in metres.

**Road**
- `Seed`: the drive's seed, as a drive in the game has one. The skyline, the gantries and the game's traffic each take
  their own seed from it, so another seed gives another city around the same road.
- `Driving`: the game's driving settings (`content/driving/driving.tres`), for its lanes, shoulders and walls.
- `Direction`: which way the bike and the traffic ride.
- `Behind` and `Ahead`: how far the road runs either side of the hero point.
- `Bend`: where the road heads, in degrees, from where it starts (0) to where it ends (1). The hero point is at
  `Behind / (Behind + Ahead)`, 0.375 by default. Higher turns the road to the rider's left. Only changes count, and the
  road always runs straight along its course at the hero point. A flat curve is a straight road; a ramp is a steady
  bend. The curve's value range is ±60°; widen it in the curve's *Min/Max Value* for sharper bends.

**Ride**
- `Lane`: the lane the bike starts in. 0 is the lane nearest screen down in the game, the rightmost riding right.
- `SpeedKmh`: how fast it rides. The trail is as long as the speed times the trail's `Lifetime` (see
  [Tuning the bike](#tuning-the-bike)).
- `RouteLength`: how far before the hero point the ride starts. Make it at least as long as the trail.
- `Weave`: how far off its lane's middle the ride is, in metres, from its start (0) to the hero point (1), positive to
  the rider's left. 3.6 is one lane over. A flat curve keeps to the lane.
- `TicksPerSecond`: how many steps a second the ride is played in. The trail gets a point every step, so more is
  smoother. The game rides at 60; the default is 240.

**Lean.** The bike leans as in the game: the rider's turn, and the bike's speed, set how far it leans. These say how the
rider turns.
- `LeanMode`:
  - **FromRide** turns as far as the ride turns off the road's direction, as the game's bike does. To lean at the hero
    point, end the `Weave` on a slope, mid lane change. A weave that levels out at the hero point leaves the bike
    upright.
  - **Fixed** eases into `Turn` over the last 30% of the ride, whatever the ride does.
  - **Upright** never turns.
- `Turn`: the turn **Fixed** holds, from −1 (fully to the rider's right) to 1 (fully to their left).
- `TurnScale`: with **FromRide**, how much more the rider turns than the ride does. 1 is as in the game; raise it to
  lean further into a gentle weave. A turn never goes past 1.
- `HoldTime`: how long the bike holds still at the hero point before the shot is ready, so the lean settles.

When the bike settles, the output prints its turn and, with the game's default lean settings, its lean angle.

**Traffic**
- `Fill`: whether the lanes are filled with the game's own traffic, from `Traffic.Settings` (`traffic.tres`).
- `TrafficSeed`: another formation, and other car types in it, without changing the scenery. −1 takes it from `Seed`,
  as the game does.
- `TrafficTime`: how far into the drive the traffic is taken. Scrub it to slide the formation along the lanes.
- `FillBehind` and `FillAhead`: how far either side of the hero point the traffic is filled in.
- `Clearance`: how close a car of the game's traffic may come to the ride before it is left out, so the bike's way is
  always clear.
- `Cars`: cars placed by hand (`ShotCarResource`), never left out. Each has:
  - `Lane`, `Along` (ahead of the hero point; negative is behind it) and `Nudge` (off its lane's middle, positive to
    the rider's left);
  - `Yaw` (turned off the road's direction, as in a lane change);
  - `CarType`: which of `Traffic.CarTypes` it is, counted from 0;
  - `PaletteIndex` (a colour of the traffic's palette), or −1 for its own `Color`.

**Car colours.** The palette and `Color` only reach a car whose scene connects its `Paint` to a `CarPaintMeshNode`.
The game's car scenes mostly pick a material of their own at random instead (`CarMaterialMeshNode`). The shot seeds
that pick from `TrafficSeed`, so a shot comes out the same every time it is rendered; change `TrafficSeed` for other
colours.

## The shots (`Reel`)

Every child of `Reel` that is a shot is captured, in order, named after the node.

- **A still** is a `Camera3D` with `ShotStillNode.cs`. Place it and set its field of view.
- **A move** is a `Path3D` with `ShotMoveNode.cs`. Draw its path in the editor; a camera follows it from its first point
  to its last over `Frames` frames (48), paced by `Ease`. It looks at `Target`, the bike by default (just above the
  origin), or along the path with `FollowPath`. Its field of view runs from `FovFrom` to `FovTo`. In the editor the camera
  stands at `PreviewFrame`; scrub it and look through the camera. The move needs a child `Camera3D` wired to it (see
  [Scene hookup](#scene-hookup)). Its frames are saved as `<Name>/<Name>_0000.png` and on, ready to import as an image
  sequence.

On the reel: `Resolution` sets the image size, `OutputFolder` where the images go, and `SettleFrames` how many frames
each image waits after its shot is shown, so the volumetric fog, which blends over several frames, settles. Raise it if
a move's fog smears.

## Tuning the bike

`Rider/Bike` shows its children (Editable Children is on), so the bike's own settings can be overridden in this scene
without changing the game:

- **The lean** is on `Rider/Bike/Lean`: `MaxLeanAngle` (25°), `LeanRate`, `StartSpeed` and `FullSpeed` (km/h). At or
  above `FullSpeed`, a full turn leans by `MaxLeanAngle`. For an exact angle, set `LeanMode` to Fixed with `Turn` 1, ride
  at or above `FullSpeed`, and set `MaxLeanAngle` to the angle you want. The editor previews the lean with the game's
  defaults; these overrides show when the scene runs.
- **The trail** is on `Rider/Bike/Trail`: its `Lifetime` (0.25 s, so about 21 m at 300 km/h), `Width`, `Glow` and
  `Color`. `Rider/Bike/Trail/Light` is a red light at the tail light, hidden as in the game; show it to wash the road red.
  The trail is a flat ribbon at the tail light's height (about 1 m), made for the game's high camera: a camera at that
  height sees it edge-on, and it all but disappears. Keep cameras a little above or below it, or move `Trail` down for
  a camera low on the road.
- **The headlight** is `Rider/Bike/Headlight`.

The rest of the look is the game's own, tuned where the [driving](../../driving/docs/driving.md#tuning) says:
- the highway's colours on `Highway`;
- the skyline and fog in their scenes;
- the motion blur on `MotionBlur` (hide it for sharp stills);
- the lights and environment on `Moon`, `CarLight`, `UnderLight` and `Environment`, copied from the driving scene.

The fog's drift is the only thing that still moves once the bike has frozen.

## How it works

| Part | Model (`models/`, pure, tested) | Node (`nodes/`) |
| --- | --- | --- |
| The shot | — | `ShotResource`, `ShotCarResource` (`authoring/`) |
| Staging it | — | `ShotDirectorNode`, the scene root |
| The road | `ShotRoad`, `ShotRoadSettings`, `ShotDrive` | the game's `HighwayNode`, `SkylineNode`, `GantriesNode`; `ShotRoadPreviewNode` in the editor |
| The ride | `ShotRide`, `ShotRideSettings`, `RidePose` | `ShotRiderNode`, with the game's bike under it; `ShotRideLineNode` in the editor |
| The lean | `ShotLean`, `ShotLeanSettings` (with the game's `Bike.Turn` and `BikeLean`) | the game's `BikeLeanNode`, driven by `ShotRiderNode` |
| The traffic | `ShotTraffic`, `ShotTrafficSettings` (with the game's `TrafficPattern` and `TrafficCarMix`) | `ShotTrafficNode`, with the game's car types |
| The shots and capturing | `ShotMove`, `ShotArgs` | `ShotReelNode`, `ShotStillNode`, `ShotMoveNode` |

- **The road.** A straight drive of the game's (`Drive.Generate`), as long as the shot's road, with the shot's own
  centre line put in place of the generated one and the shot's `Seed` as its seed. It is handed to the game's highway, skyline and gantries through their
  `OnPrepared`, as the driving scene does. In the editor, where they do not run, `ShotRoadPreviewNode` draws the road
  from the highway's own geometry (`PieceGeometry`) as its own mesh, and `ShotRideLineNode` draws the ride.
- **The ride.** In the running scene, `ShotRiderNode` plays the ride one step a physics tick, with the tick rate raised
  to `TicksPerSecond`. Every step it moves itself, and the bike with it, and tells the bike's trail where it is
  (`Moved`) and its lean how fast it goes and how far it turns (`SpeedChanged`, `TurnChanged`), as the game's bike does.
  The trail and the lean are the game's own, so they come out as in the game. At the hero point it stops, holds for
  `HoldTime` while the lean settles, puts the tick rate back and says the shot is ready (`Settled`). The bike itself is
  never handed a drive, so it stays put and its own signals stay silent. Every connection may be deferred: the trail
  reads its own position, and nothing moves before the next tick.
- **The traffic.** The game's own formation (`TrafficPattern.Around`) around the hero point at `TrafficTime`, placed on
  the road as the game places it and painted as the game's car spawner paints it. Each car is the type the game picks
  for it (`TrafficCarMix.Pick`) from `Traffic.CarTypes`, set as on the driving scene's `CarSpawner`, and keeps the room
  the largest type needs. The cars within `Clearance` of the ride are left out, and the cars placed by hand are added.
  The car scenes also run in the editor.
- **Capturing.** The window renders at `Resolution` (*Viewport* stretch mode), so what is captured, motion blur
  included, is the full-size image. `Framed` hands the fog and the motion blur the camera shown, as the driving camera
  does. The blur streaks the scenery back past the bike.

What the editor previews (the road's and the ride line's meshes, the cars, and the bike's pose) is never saved with the
scene.

## Scene hookup

`scenes/trailer/shot.tscn` is wired as follows; a new shot scene needs the same:

1. Root `Shot` (`Node3D`, `ShotDirectorNode.cs`), `Shot` set to a `ShotResource`.
2. Children at the origin, set up as in `scenes/driving/driving.tscn`:
   - `Highway` (`HighwayNode.cs`);
   - `Gantries` (`GantriesNode.cs`, with its `Settings`, `GantryScene` and `Signs`);
   - instances of `scenes/skyline.tscn`, `scenes/driving/under_fog.tscn` and `scenes/driving/motion_blur.tscn`;
   - `Moon`, `CarLight`, `UnderLight` and `Environment`.
3. Children `RoadPreview` (`MeshInstance3D`, `ShotRoadPreviewNode.cs`) and `RideLine` (`MeshInstance3D`,
   `ShotRideLineNode.cs`) at the origin, both with *Cast Shadow* off.
4. Child `Traffic` (`Node3D`, `ShotTrafficNode.cs`) at the origin, with `CarTypes` set as on the driving scene's
   `CarSpawner` (`scenes/driving/traffic_car.tscn`, `traffic_car2.tscn` and `traffic_car3.tscn`, weighted 0.7, 1 and
   0.7) and `Settings` set to `content/driving/traffic.tres`.
5. Child `Rider` (`Node3D`, `ShotRiderNode.cs`), with `Bike`, an instance of `scenes/driving/bike.tscn`, under it at its
   origin. Turn on Editable Children on `Bike` to tune its trail and lean.
6. Child `Reel` (`Node`, `ShotReelNode.cs`):
   - with its stills: `Camera3D`s with `ShotStillNode.cs`;
   - with its moves: `Path3D`s with `ShotMoveNode.cs`, each with a child `Camera3D` `Camera`. Inside the move, connect
     `Placed(transform)` → `Camera.set_global_transform`, `FovChanged(fov)` → `Camera.set_fov` and `Selected()` →
     `Camera.make_current`.
7. Connect `Shot.Prepared(drive)` → `Highway.OnPrepared`, `Gantries.OnPrepared` and `Skyline.OnPrepared`.
8. Connect `Shot.Previewed(drive)` → `RoadPreview.OnPreviewed`.
9. Connect `Shot.Staged(stage)` → `Traffic.OnStaged`, `Rider.OnStaged`, `RideLine.OnStaged` and `Reel.OnStaged`.
10. Connect the rider's signals:
    - `Rider.Moved(position, distance)` → `Rider/Bike/Trail.OnBikeMoved`;
    - `Rider.SpeedChanged(speed)` → `Rider/Bike/Lean.OnBikeSpeedChanged` and `MotionBlur.OnBikeSpeedChanged`;
    - `Rider.TurnChanged(turn)` → `Rider/Bike/Lean.OnBikeTurnChanged`;
    - `Rider.Settled()` → `Reel.OnSettled`.
11. Connect `Reel.Framed(transform, fieldOfView, flow)` → `UnderFog.OnCameraFramed` and `MotionBlur.OnCameraFramed`.

Do not connect anything to `Bike` itself: the rider stands in for it.
