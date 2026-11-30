# The jolt when the bike takes a fork: findings

Testers see a jolt on some systems when the bike turns into one leg of a fork. Two causes were suspected: the rest of
the road being generated, or the camera snapping onto the chosen route. This is what the measurements show, and what
the fix for the first finding changed ([After the fix](#after-the-fix)).

## How it was measured

- **Telemetry** ([detours.md](detours.md), under *Telemetry*). `RouteChangeAppliedEvent` times every part of the scene that
  takes in the changed road. `FrameHitchEvent` records every frame that runs more than one physics step or lasts longer
  than two, with the garbage collector's pause in it.
- **The fork jolt probe** (`tests/godot/fork-jolt-probe.tscn`, see the [README](../../../tests/godot/README.md)). It
  rides the real scene, with real physics, at full throttle through three forks. It rides it as it is, in both
  directions, and again with one cause taken away at a time.
- **The camera's target in the domain model.** `CameraFraming.RoadTarget` was traced step by step along a lane through
  a branch and its join.

The runs were headless in a cloud container: Godot 4.7.2, physics at 60 Hz, at most 8 physics steps a frame, Jolt
Physics. Headless, the renderer does nothing, so these are the CPU's costs only: a lower bound. Uploading meshes to the
GPU and compiling pipelines (d3d12 on Windows) come on top, on the systems that show the jolt.

## Finding 1: the rebuild stalls the frame the fork is taken in (confirmed)

The fork is taken for good as the bike passes the nose. In that one physics step, `DrivingNode` builds the road on to
the next split, and every part connected to `RouteChanged` takes it in, on the main thread and synchronously. Over six
forks in the full scene:

| Part | ms (min – max, mean) | Pure model or engine |
| --- | --- | --- |
| `Skyline.Layout`: `Skyline.Extend`, towers for every new section, each with a `SightClearance` | 25 – 77, **49** | pure |
| `Highway.Geometry`: `PieceGeometry.Build` for every new 100 m chunk | 6.5 – 11, 9.0 | pure |
| `Highway.Walls`: a `ConcavePolygonShape3D` and `StaticBody3D` for every chunk | 5.6 – 7.6, 6.9 | engine |
| `Highway.Meshes`: an `ArrayMesh` with 5 surfaces, and a `MeshInstance3D`, for every chunk | 5.0 – 7.3, 6.4 | engine (no GPU upload headless) |
| `Take`: `RouteGenerator.Take` | 0.4 – 11, 2.8 | pure (the highest the first time: JIT) |
| `Prune` | 0.0 – 12, 2.5 | pure |
| `LaneGuide`, `Gantries.Place`, `Skyline.Draw`, `Traffic.Road`, `Gantries.Layout` | about 1 or less each | |
| **All of `RouteChanged`** | **45 – 107, 76** | |

The frame that step ran in took **56 – 138 ms**, which is 3 to 8 physics ticks. The next frame then ran **2 to 7
physics steps** at once, to catch up. The bike, the camera and the traffic all move once a physics step, so the whole
picture jumps forward that far in one frame. That is the jolt.

Without the rebuild (no-rebuild, where the drive is still built on but nothing in the scene takes it in), the frame the
fork is taken in took 8 – 13 ms. It never ran more than one physics step, and no `FrameHitchEvent` was published
within a second of any fork. The model's own `Take` and `Prune` cost about 1 ms there.

So the rest of the road being generated is the cause, though mostly not the road itself. The largest share is the
**skyline's layout** for the new road, about two thirds. Then comes the **highway's chunks**: their geometry, meshes
and wall collision, in about equal parts. This also explains "on some systems". The jump shows only when the step runs
longer than about two physics ticks (33 ms). The work is all on one thread, so a fast CPU keeps it under that and a
slower one does not. On a system that also has to upload the meshes or compile pipelines, it is worse.

## Finding 2: the camera does not snap at the nose (ruled out as the jolt)

The camera eases from between both branches onto the one taken over `ForkRelease` (40 m) past the nose. Measured one
physics step at a time, the change in its move across the road there is at most **3.5 cm a step**. Without the ease
(`ForkRelease` 0) it is 38 cm: a snap. With the ease it is three times the 1.3 cm of an ordinary bend's p99, but
smooth. It is the same with and without the rebuild, and the same on every system. It also comes as the bike runs into
a leg that bends away, so the camera pans at up to about 55 m/s across the road, against 37 m/s on bends. That pan is
expected, not a step.

## Finding 3: the camera kicks at the end of every branch (confirmed, separate)

About **210 m after the nose**, at the end of the branch, where it joins the full-width road again, the camera's move
across the road changes by **10 – 11 cm in one step, twice, about 10 m apart**. This is three times the ease at the
nose. It happens with and without the rebuild, in both directions.

The cause is in the model:
- `RouteGenerator.Take` starts the next trunk half a branch's width outward from the branch's centre line, because the
  new lanes open on the outer side.
- `CameraFraming.RoadTarget` follows each section's centre line.

So its raw target steps by **1.76 m twice**: once when the point it looks ahead to (`Lead`, 16.6 m on 16:9) crosses
into the trunk, and again when the bike does. `Follow`'s smoothing (4 a second) turns each step into a kick.
`tests/godot/detour-verification.tscn` checks the camera's smoothness only up to 100 m past the release, so it does not
reach the join. This comes about 2 s after the bike takes the fork, not as it turns into the leg. It may still be part
of what testers feel.

## Finding 4: garbage collection pauses, anywhere on the drive (confirmed, separate)

Once in every ride, away from any fork and with or without the rebuild, a frame took **85 – 117 ms**, of which the .NET
garbage collector paused the game for **70 – 100 ms**. The next frame then ran 4 to 6 physics steps. It looks the same
as a fork's jolt, but it lands wherever the collector runs. The frames forks were taken in had no GC pause. What
allocates enough to cause it was not looked into.

## Not measured here

- What the GPU side adds on the systems that show the jolt: uploading the new meshes, and any pipeline compiled the
  first time something is drawn. The headless probe cannot see it. A debug build played there through a few forks
  records it: the session CSV (`user://telemetry/`, or `res://telemetry/` from the editor) has a `FrameHitchEvent` next
  to every `ForkTakenEvent`. If its `FrameMs` is well above the `RouteChanged` time for that revision, the rest is the
  engine's and the GPU's.

## After the fix

The rebuild (finding 1) is now worked out ahead of the fork, off the main thread, for both of its outcomes. Taking the
fork picks one, and the highway adds its new stretches 3 a frame ([detours.md](detours.md), under *Worked out
ahead*). The same probe, over the same six forks of the full scene:

| | Before | After |
| --- | --- | --- |
| Main thread on the step the fork is taken in (`RouteChanged`) | 45 – 107 ms, mean 76 | 2.5 – 20 ms, mean 6.5 |
| The frame the fork is taken in | 56 – 138 ms | 13 – 38 ms |
| Most physics steps in one frame after it | 2 – 7 | 1 |
| Frames adding the new stretches (`Highway.Stretches`) | — | 1.4 – 3.0 ms each |

The work now done off the main thread (`.Background`) takes as long as it did, or longer since it runs for both sides:
26 – 149 ms for the towers, 5 – 69 ms for the road's geometry, 1 – 17 ms for the outcomes. None of it holds a frame
up, and it is done a split before the bike gets there.

What was left:
- **The first fork of a drive** cost 20 ms on the main thread, its frame 38 ms. That was code running for the first
  time: in the second ride of the same process, the first fork cost 4.4 ms. Now the start is taken in the way a fork is
  ([detours.md](detours.md), under *The start is a fork taken*), so that code has already run once by the first fork.
  On the next run, the first fork cost 6.9 ms on the main thread against 23 ms before, and its frame 19 ms against
  47 ms. Preparing the drive got shorter, not longer: 409 ms against 579 ms in a fresh process, and 36 ms against
  62 ms in a warm one. The road through the first split is built over the first frames, none longer than 17 ms.
- **Garbage collection** (finding 4) is unchanged: once a ride, a 70 – 95 ms pause. In one ride it came 11 m after a
  fork, in the second after the frame the fork was taken in, and it was a full collection. The work ahead allocates
  much as the rebuild did, now on another thread, and a collection stops every thread, the main one too. So it may
  bring a collection on sooner, but it is not new. What allocates enough to cause it is the next thing to look into.

The detour verification checks that the road built on past each fork is all there while the bike is still further from
where it starts than the camera can see, with 50 m to spare: it was there 204 – 219 m before the bike, against 67 m of
sight.

## Still to fix

- **The join's camera kick** (finding 3). Ease the camera from the branch's centre onto the full-width road's over the
  widening, the way it eases onto a branch past the nose.
- **The GC pauses** (finding 4). Find what allocates per frame. Check telemetry from a system that shows the jolt
  first: `FrameHitchEvent` records `GcPauseMs`.
- **The GPU side**, on the systems that show the jolt, is still unmeasured. The new stretches now reach the GPU 3 a
  frame rather than all at once, which should help if that was part of it.
