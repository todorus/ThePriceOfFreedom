# Godot verification

Every verification scene ends with `VerificationExit.Quit(this)` (or `VerificationExit.Quit(this, 1)` on a failure), not
`GetTree().Quit()`, and loads its scenes with `VerificationScene.Load(path)`, not `GD.Load<PackedScene>(path)`. Both
run the .NET finalizers that are due first (`Finalizers.Drain()`, `addons/blipsblops/util/Finalizers.cs`); otherwise a
scene can exit with code 134 on the finalizer thread:

- at exit, a C# wrapper finalized while Godot shuts down, after the resource cache is cleared, segfaults, after the
  scene printed its pass marker;
- a scene freed and loaded again (a synchronous run, then a deferred one) can get back a cached resource with a C#
  script whose wrapper was collected but not yet finalized, and the debug build stops at
  `CRASH_COND(gchandle.is_released())` in `mono_object_disposed_baseref` (hud-mirror on CI).

## Rendered custom-building lines

`building-lines-verification.tscn` requires a real GPU-backed Forward+ renderer; the headless dummy renderer cannot
exercise compositors. It checks flat duplicated triangle geometry without diagonals, ordinary slopes, depth steps,
sharp folds, smooth spheres, hidden rear geometry, independent overlapping colors, opaque depth, transparent marker
order, camera movement/zoom, all three camera projections, viewport resizing, width/opacity/energy updates,
hiding/showing, alternate triangulations, the actual tower and the city map. It alternates synchronous and deferred render connections.
It also resizes the real game window through 800×450, 1600×900 and back with `canvas_items` scaling and a fixed
640×360 logical base. Diagnostics report logical, window, capture, line/depth texture and output-image dimensions;
all rendered buffers must match the window after settling. Pixel checks cover consistent default line width,
opaque depth occlusion and marker ordering at both sizes. Tower and pixel-check captures are saved as
`/tmp/building-lines-tower-window-<width>x<height>.png` and `/tmp/building-lines-window-pixels-<width>x<height>.png`.
It saves each fixture to `/tmp/building-lines-<fixture>.png` and prints `BUILDING LINES VERIFICATION PASSED`.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
/home/todorus/Apps/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 --path . --rendering-method forward_plus --resolution 512x512 tests/godot/building-lines-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

The opt-in editor scene checks that the capture follows the primary editor viewport's camera and resolution,
and saves `/tmp/building-lines-editor.png`:

```sh
/home/todorus/Apps/Godot/Godot_v4.7.2-stable_mono_linux.x86_64 --editor --path . tests/godot/building-lines-editor-verification.tscn
```

Keep the verification build in place until all Godot suites have completed; a normal build excludes test nodes.

## Traffic verification

This suite runs the actual driving scene in Godot, including physics collision
queries and character movement against cars, including the speed a contact leaves the
bike with and the speedometer falling to it (its unit keeping its place), the motion blur's strength across its speed window, and the drive's
distance left and arrival (slow-down, hold, fade and the request for the start menu). It checks both travel directions with
synchronous and deferred scene connections, lane changes, spawning and despawning,
headlights, deterministic paint, private instance materials, the empty palette,
resource notifications and snapshots, edited collision bounds, reinitialization,
stale frames/configurations and missing scene/bounds warnings. Paint is opt-in per mesh, so the paint checks
(deterministic paint, private instance materials, the empty palette) run on the cars whose type carries a
`CarPaintMeshNode`, and at least one type in the driving scene must. For the car types, it checks that each car is the type
its id picks, that every type of the driving scene drives in the traffic, that the largest type's bounds configure the
traffic, that a type weighing 0 never spawns, and that an invalid type is skipped with a warning while the rest spawn.

The test node is excluded from normal game builds. From the repository root:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . --log-file /tmp/traffic-verification.log tests/godot/traffic-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Use the Godot 4.7.1 Mono executable installed on your machine in place of
`godot`. Success prints `TRAFFIC VERIFICATION PASSED` and exits with code 0;
a failed assertion exits with code 1. Configuration warnings are expected:
the suite intentionally removes the car types and bounds to verify traffic stops.

Run the normal .NET suite separately with
`dotnet test --solution InteractiveFiction.sln`. The Godot suite is a headless
behaviour check; assess the rendered look in the editor.

## Car lines capture

`tests/godot/car-lines-capture.tscn` renders `scenes/driving/traffic_car.tscn` from the front and the rear with each material
of its palette, with and without the line overlay ([traffic-cars.md](../../src/driving/docs/traffic-cars.md#lines)).
It checks that the overlay draws lines, inside the body as well as along the silhouette, and that every pixel it
changes is the line colour (or a darker tint of it behind the glass). It saves `car-<material>-<view>.png` and
`car-<material>-<view>-plain.png` to `--out` (default `/tmp/car-lines`). It needs a real renderer; without a GPU,
Xvfb and lavapipe run Forward+:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
xvfb-run -a -s "-screen 0 1600x900x24" godot --path . --resolution 1600x900 tests/godot/car-lines-capture.tscn -- --out=/tmp/car-lines
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `CAR LINES CAPTURE PASSED`.

## Traffic mix capture

`tests/godot/traffic-mix-capture.tscn` shows a designer the traffic's car types. It renders every type of
`CarSpawner.CarTypes` in the driving scene side by side (`car-types-front.png`, `car-types-rear.png`), then rides the
bike along the shoulder of the driving scene's road and saves the game's view three times (`drive-1.png` …
`drive-3.png`) and a view from above at the end (`overview.png`) to `--out` (default `/tmp/traffic-mix`). It prints how
many cars of each type it met against the share their weights ask for, and fails if a type with a weight never drove.
The ride is short, so expect the counts to stray from the weights; `TrafficCarMixTests` checks the ratio over many cars.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
xvfb-run -a -s "-screen 0 1600x900x24" godot --path . --resolution 1600x900 tests/godot/traffic-mix-capture.tscn -- --out=/tmp/traffic-mix
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `TRAFFIC MIX CAPTURE PASSED`.

## Nav display capture

`tests/godot/nav-display-capture.tscn` plays the driving scene into a wrong fork and saves the nav display as it is
drawn: the split coming up, in the fork before its nose, down the leg of the fork taken, rerouting twice (to see the
spinner turn), and the detour's own split after it. Each is saved whole and as the nav panel alone, three times
enlarged. While it reroutes, it checks only the spinner is drawn in the panel, as a ring round the panel's middle, and
that it turns. It needs a real renderer; without a GPU, Xvfb and Mesa's lavapipe (`mesa-vulkan-drivers`) run Forward+:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
xvfb-run -a -s "-screen 0 1600x900x24" godot --path . --resolution 1600x900 tests/godot/nav-display-capture.tscn -- --out=/tmp/nav-display
dotnet build InteractiveFiction.csproj -m:1
```

With `--left` after `--` it drives to the left, where the panel sits bottom left and its arrows point left. Success
prints `NAV DISPLAY CAPTURE PASSED`.

## Detour verification

`tests/godot/detour-verification.tscn` checks the driving scene carries the detour hookup in
[detours.md](../../src/driving/docs/detours.md#scene-hookup), and plays it synchronously and deferred, in both
directions of travel. The bike rides into the correct fork's lanes at the first split and changes to the wrong fork
only just before its nose. It then takes the way back at the detour's own split. It checks:
- the fork taken is the one the bike changed to;
- until the nose, the camera frames the road exactly as a second camera does for a bike straight down the middle of
  that fork, so it leans towards neither branch;
- past the nose it follows the fork taken, and its move across the road never changes by more than 0.15 m from one
  step to the next;
- the nav display, as drawn, shows the first split's lanes (the correct fork's marked) and how far it is from the
  start and as the bike rides up to it; the same split without a distance while the bike is down the leg of the fork
  it took; out of the wrong fork's leg only the rerouting indicator, for its 3 s with the bike held still; then the
  detour's own split; and out of the correct fork's leg, straight away and without rerouting, the main route's next
  split or the finish;
- the drive opens with only the road the bike starts on, and the road through the first split comes straight after,
  built within a second;
- the road built on past each fork is added over several frames, and is all there while the bike is still further from
  where it starts than the camera sees ahead on the widest screen, with 50 m to spare;
- the wrong fork publishes a `ForkTakenEvent` (also as telemetry JSON), and pushes the distance left back by a
  kilometre;
- the road and its traffic are built on;
- the way back merges onto the main route, which carries on to its next split.

It is built and run the same way; success prints `DETOUR VERIFICATION PASSED`:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/detour-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Glance verification

`tests/godot/glance-verification.tscn` rides the bike, with real physics and no traffic, into the two places where the
road's solids could hold it, in both directions of travel:
- **a gantry's base**, on either side, steering out against the wall until the bike is held or reaches the base;
- **a fork's nose**, ridden into straight, just above and just below its middle.

Then the steering is let go, and at full throttle the bike must get 5 m past the obstacle within 2 s. At the nose it
must also touch it and keep 80% of its speed. Every ride prints how it went. Without the base's wedge the bike stays
held against the base. Without the rounded nose, the walls' flat ends take about 40% of its speed. See
[gantries.md](../../src/driving/docs/gantries.md) and [detours.md](../../src/driving/docs/detours.md).

It is built and run the same way; success prints `GLANCE VERIFICATION PASSED`:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/glance-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## HUD mirror verification

`tests/godot/hud-mirror-verification.tscn` asks the driving scene for a drive to the left, then to the right, then to
the left again, and checks that the HUD follows the direction of travel:
- the speedometer sits in the bottom-right corner and the nav panel in the bottom-left on a drive to the left, each
  exactly where the mirror image of its authored placement puts it, and both back as authored on a drive to the right;
- every lane on the nav display is flipped on a drive to the left, and only then;
- the input instructions show the left arrow and the stick pushed left for accelerating and the right ones for braking
  on a drive to the left, on the keyboard and the controller, and the other way round on a drive to the right.

It runs once with the scene's own connections and once with every one of them deferred; `--deferred` after `--` runs
only the deferred pass. Success prints `HUD MIRROR VERIFICATION PASSED`:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/hud-mirror-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Fork jolt probe

`tests/godot/fork-jolt-probe.tscn` measures what happens when the bike takes a fork. It is a probe rather than a test,
used to find the jolt testers see there ([fork-jolt.md](../../src/driving/docs/fork-jolt.md)). It rides the real
driving scene, with real physics and at full throttle, in one lane through three forks. It ignores collisions so
traffic cannot slow it. It rides five times:
- the full scene, in both directions;
- with the highway, skyline, gantries, traffic and nav display not handed the changed road, so nothing is rebuilt;
- with no rebuild, and the camera's `ForkRelease` at 0 m and at 200 m.

For each fork it prints:
- the `RouteChangeAppliedEvent` timings of the step the fork was taken in;
- the frame that step ran in, and the physics steps of the frames after it;
- the longest frame within a second.

It also prints long frames away from forks, with the GC pause in them, and how sharply the camera's move across the
road changes at forks against on ordinary bends. It writes every frame, physics step and event to CSV in
`user://fork-jolt-probe/`, next to `report.txt`. It rides in real time and takes about four minutes:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/fork-jolt-probe.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Headless, the renderer does nothing, so the meshes' upload to the GPU and any pipeline compilation are not in its
times: what it measures is the CPU's share, a lower bound.

## Mission verification

`tests/godot/mission-verification.tscn` plays a mission through the real main scene, its event bus, world, scene
switcher and story service (see [missions.md](../../src/missions/docs/missions.md)). It imports
`tests/godot/mission_story.ink.json` (compiled from `mission_story.ink`), opens the city map with its story node
playing the import, and picks the mission (from the Garage to High Garden) on the map. It checks:
- the map offers the mission at its start, with its destination and description;
- the dialog publishes a `MissionChosenEvent` and does not select the choice itself;
- the story is suspended and stored, with matching request ids, before the driving scene opens;
- the mission carries its `time:1000` limit, and the suspension awaits `mission_deadline_met`;
- the drive is the start menu's 3 km drive, with the city map as its `ReturnScene`, the 1000 s limit and High Garden
  as its `Destination`;
- the countdown shows on the drive, reads `16:…` and runs down frame by frame, its `:` and `.` keeping their places;
- once the bike arrives (the clock is told so, rather than riding 3 km), the clock completes the race, as do the
  arrival and the drive result it signals, and publishes a `DriveFinishedEvent` with the deadline met, `MissionOutcomeNode` moves the player to High Garden through the world's
  owner, sets `mission_deadline_met` on the suspended story and the service takes it;
- the city map comes back, the service hands the suspended story back with the outcome, and the story goes on with
  the line after the mission's choice (`…, on time.`), at a later turn, and the dialog shows none of what came before
  the drive (`Ready to ride.`);
- picking the conversation it offers next moves the player back to the Garage, with a `ConversationChosenEvent`, a
  world change answered by its id and then the story's choice, and the story goes on (`Home again.`) and ends. The
  dialog shows only that new dialogue, none of the line before the conversation.

The bus records an event after the ones published while it is delivered, so the order recorded cannot show that the
move was answered before the story went on; the request ids show the chain, and the nodes' code holds the order.

`mission_story.ink` includes the `variables.ink` beside it, a copy of every story's; a domain test checks the copy,
and that `mission_story.ink.json` matches its source.

It is built and run the same way; success prints `MISSION VERIFICATION PASSED`:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/mission-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Save game verification

`tests/godot/save-game-verification.tscn` plays the save game ([save-game.md](../../src/savegame/docs/save-game.md))
through the real main scene, the `SaveGame` autoload and the start menu's buttons, with the city map playing
`mission_story.ink.json` as its own story (not an import, so it is saved), saving to
`user://save-game-verification.json` so the player's save is left alone. It checks:
- without a save, Continue and Clear save are greyed out, and New game starts without asking, dropping any suspended
  story;
- the map hub is saved, at the turn it offers, with the story's id and the world's sections; a snapshot for another
  turn is rejected;
- picking the mission and leaving mid-drive saves nothing; Continue then offers the same hub at the same turn, the
  story going on from the save without reading a line;
- completing the drive saves the next hub with the player at High Garden; Continue resets the world and loads it
  back, the player at High Garden, and offers the conversation again;
- New game over a save asks first; cancelling keeps the save, confirming deletes it, resets the world and starts the
  story from the top;
- Clear save deletes the save and greys Continue out again.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/save-game-verification.tscn
godot --headless --path . tests/godot/save-game-verification.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `SAVE GAME VERIFICATION PASSED`. The deferred pass makes every persisted connection of the scenes the
switcher loads deferred, the start menu's confirmation dialog and toasts included.

## Map options capture

`tests/godot/map-options-capture.tscn` opens the city map through the real main scene with
`tests/godot/map_options_story.ink.json`, which offers a conversation and a mission at Kinashi Tower and a conversation
at Bravo Labs, and saves three screenshots to the folder given with `--out=` (by default `/tmp/map-options`):
`offer.png` (nothing pointed at, every option listed), `keys.png` (two steps down the list with the keys, so the
tower's mission is selected, its row pink and its route drawn), `mouse.png` (the mouse over the icon at Bravo Labs,
their row pink) and `row.png` (the mouse over the list's first row, the tower lit on the map). It then clicks that row
and fails unless that picks the tower's conversation. It needs a display:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
xvfb-run -a -s "-screen 0 1440x1024x24" godot --path . --resolution 1440x1024 tests/godot/map-options-capture.tscn -- --out=/tmp/map-options
dotnet build InteractiveFiction.csproj -m:1
```

## Map click verification

`tests/godot/map-click-verification.tscn` clicks a map option with a real mouse on the real city map. It opens the map
through the main scene with `tests/godot/map_options_story.ink.json`, warps the cursor onto the only icon at Bravo
Labs until Godot hovers it, and clicks. The pick leaves Bravo Labs without options, so the hovered icon is removed,
and Godot raises `mouse_exited` on it in the middle of the removal. It checks the option is picked once, the
conversation goes on to the story's end, and the icon is gone. Before the fix, that `mouse_exited` re-entered the
markers' update and `ContainerExt.SyncChildren` spun forever on a removal Godot refused ("Parent node is busy adding/removing
children"): the run hung, as the cover-up did on *Hear the Shepard out*.

Godot tracks no mouse hover headless, so it needs a display; run it with `timeout`, as a regression shows as a hang:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
timeout 120 xvfb-run -a -s "-screen 0 1440x1024x24" godot --path . --resolution 1440x1024 tests/godot/map-click-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `MAP CLICK VERIFICATION PASSED`.

## Bark verification

`tests/godot/bark-verification.tscn` checks the city map carries the bark hookup
([dialog-view.md](../../src/dialog/docs/dialog-view.md#barks)), that the Reporter has all 19 placeholder sets with
their clips loaded, in the order of their file numbers, and that every principal has exactly the barks of their
`bark_sheets/barks.csv`, in its order, each in `barks/<id>.tres` beside them with its recordings loaded, in the order
of their file numbers (`barks/audio/<Folder>_<id>_<n>.ogg`). A line with one of those barks (the Shepard's
`no_need_to_yell`) plays one of its recordings, and the dialog shows it and the next line as usual. It then wires a presenter to a
`DialogBarkNode`, synchronously and deferred, and checks `bye-1` to `bye-3` play those variations, `bye-0` and `bye-9`
clamp to the first and last, 30 random `bye`s play only its variations and all three of them (seeded), a new bark cuts
in whatever its capitalisation, an unknown bark, a bark without clips, narration and an untagged line change nothing
(and the dialog goes on past the bark without clips), and a new dialogue silences the bark. It is built and run the
same way; success prints `BARK VERIFICATION PASSED`. Three warnings per pass (an unknown bark, a bark without clips and
a bark on narration) are expected:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/bark-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Music verification

`tests/godot/music-verification.tscn` checks the music ([music.md](../../src/music/docs/music.md)) and the location
music ([location-music.md](../../src/music/docs/location-music.md)), in four parts:

- **The hookup.** The `Music` autoload is a `MusicNode` with **Process Mode** `Always`, on the `Music` bus. The start
  menu (`Music`), the city map (`Music`) and the drive (`DrivingMusic`) each carry a `MusicCueNode` on the
  `background` channel with the ids `menu`, `map` and `driving`, a looping Ogg Vorbis stream, and no music player of
  their own; the drive's pauses with the game. The city map carries `scenes/location_music.tscn` as `LocationMusic`,
  with the four tracks of `content/music/location/`, each a looping Ogg Vorbis stream, and no warnings.
- **The channels.** With fades of 0.3 s, it sends requests to a music node of its own and checks:
  - a clip fades in on the `Music` bus, and asked for again plays on without starting over or publishing a change;
  - a second channel plays over the first, and a crossfade on one, with both clips playing halfway, leaves the other
    alone and frees the old clip's player afterwards;
  - a stop fades only its channel out, and a silent or unknown channel changes nothing;
  - three clips in a row settle on the last one;
  - a clip fades in and plays on while the game is paused, and a clip that pauses with the game pauses.
- **The location music.** It feeds lines and events to `scenes/location_music.tscn`, its requests handed to that
  music node, and checks:
  - an untagged line asks for nothing, and `#bgm_garage` asks for the garage on the `location` channel;
  - the garage, asked for again in other capitals, plays on;
  - `#bgm_high_garden` crossfades;
  - an unknown id and `#bgm_stop` only fade out;
  - the map, the story's end, its failure and a change of scene each fade out;
  - a track registered as `Stop` is warned about, in the editor too, and never plays.
- **Through the game.** It plays `location_music_story.ink.json` (compiled from `location_music_story.ink`) on the
  city map through the main scene and the `Music` autoload. The start menu plays its theme and the city map its own.
  The location tracks go garage, none (the map), Kinashi Tower after the drive, none (the map), High Garden after the
  conversation, then none (`#bgm_stop`). An unknown id leaves it silent. No location music plays in the drive, whose
  theme takes over from the map's and gives way to it again. Last, it opens the city map again and goes to the start
  menu while the garage plays: the location music stops and the menu's theme comes back.

Success prints `MUSIC VERIFICATION PASSED`. Three warnings are expected: two unknown ids (`yamamoto`, `nowhere`) and
the track called `Stop`:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/music-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Reveal cut-off probe

`tests/godot/reveal-probe.tscn` checks that every dialog paragraph fades in completely, whenever in the frame it
arrives. It began as the probe that reproduced the reveal stopping part way at high refresh rates
([reveal-cut-off.md](../../src/dialog/docs/reveal-cut-off.md)). It rebuilds the city map's dialog panel and plays 40
rounds of a narration line, a speech line and a `[Continue]` choice, pressing Continue with a real `ui_accept` after a
random (seeded) wait. Every fourth round, a three-button choice follows directly. It checks:
- each paragraph is fully shown when the column reports it revealed;
- the view is at the bottom at every press;
- every paragraph is still fully shown after the panel narrows halfway.

`-- --deferred` connects `LineRevealed` and `ChoicePicked` deferred, and `-- --physics-tps N` changes the physics
rate. Success prints `REVEAL VERIFICATION PASSED`; a failure exits with 1.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . --fixed-fps 60 tests/godot/reveal-probe.tscn
godot --headless --path . --fixed-fps 144 tests/godot/reveal-probe.tscn
godot --headless --path . --fixed-fps 144 tests/godot/reveal-probe.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

## Chapter verification

`chapter-verification.tscn` plays `chapter_story.ink.json` (compiled from `chapter_story.ink`) on the real city map,
through the main scene, and checks the chapter screen and the power shift
([chapters.md](../../src/chapters/docs/chapters.md)). The chapter screen must show `CHAPTER 7` and the title, write
33 into every `<id>_power_at_chapter_start`, and keep the story waiting until its animation is over. The power shift
must read the power, show three characters with images, have bars partway up midway through and at 43, 28 and 28 at
the end, and show the choice after it only once it is done. Each screen ends the dialogue: once the line after the
power shift is shown, the dialog's column must not hold the line before it (`Power moves.`), and telemetry must show
the new dialogue starting, as a `MapOptionsWithdrawnEvent` after the power shift. Each run checks one pass: by default the scenes'
connections stay as they are; with `-- --deferred`, every scene connection of the screens and the dialog's presenter
is made deferred. The `Opened → AnimationPlayer.play` connections carry a bound argument, which C# cannot make
again, so those stay as they are. With a display, it saves `chapter-screen-*.png`, `power-shift-filling-*.png` and
`power-shift-*.png` in `CHAPTER_CAPTURE_DIR` (default `/tmp`).

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/chapter-verification.tscn
godot --headless --path . tests/godot/chapter-verification.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `CHAPTER VERIFICATION PASSED` and exits with code 0. To see the screens, run it without `--headless`.

## Credits verification

`credits-verification.tscn` plays `credits_story.ink.json` (compiled from `credits_story.ink`) to its end on the real
city map, through the main scene, and checks the end and the credits ([credits.md](../../src/credits/docs/credits.md)).
Every credits screen that comes in is given credits of the verification's own, built in code: the title *Fixture
Runner*, four entries (one without a name, which must be left out), two test images, generated silent clips, a looping
track, and short timings (title hold 0.5 s, transition 0.3 s, credit hold 0.6 s). Ada has two pairs: red with a 1.2 s
clip under a 0.3 s minimum, then green without sound for 0.6 s. Grace has none. Hedy has two: a 0.4 s clip without an
image under a 0.8 s minimum, then green with a 0.5 s clip.

- The dialog must end on The End, a button that fades in and has the focus.
- Pressing it twice must open the credits once. They must fade in over the map, headed with the fixture's title and
  subtitle, centred, with the pages waiting a page below the screen. The track must crossfade in on the `background`
  channel of the `Music` autoload, from the map's theme.
- Each page must be as large as the roll, read the person's role (Blinker Bold, hidden without one) and name (Blinker
  Regular), and show no image before its pairs play, with its image half hidden when no pair has an image. The text
  and the image must swap sides with every page, the first with its text on the left.
- The first page must come once the title has held, moved a page up, with Ada's red image fading in. Her second pair
  must wait for her clip, though its minimum is shorter, then crossfade to green. Her green image must still show as
  her page moves off. Grace's page must hold for the credit hold. Hedy's first pair must show no image and hold for its
  minimum, longer than its clip, before green shows. Each page must come in turn (`CreditShownEvent` 1, 2, 3), the
  pairs must start in order, and each page must take at least its pairs and their delays. The clips must play in
  order. The credits must then end (`CreditsEndedEvent(false)`), ask for the start menu once, and the menu's theme
  must crossfade back.
- A second story then ends the same way. There, Accept during the fade-in must change nothing, and Accept on Ada's page
  must cut the credits short (`CreditsEndedEvent(true)`) before every page has shown, silence the voice, and go back
  to the start menu.
- Last, a real press of the start menu's **Credits** button must open `credits.tscn`, which must show the credits by
  itself. Accept must cut them short and bring the start menu back, with one request for each scene.

Each run checks one pass: by default the scenes' connections stay as they are. With `-- --deferred`, every scene
connection of the credits screen and of the dialog's column and presenter is made deferred, except the
`Opened`/`Closing → AnimationPlayer.play` connections, whose bound argument C# cannot make again. With a display, it
saves `credits-the-end-*.png`, `credits-title-*.png`, `credits-page-*.png`, `credits-start-menu-*.png` and
`credits-from-menu-*.png` in `CREDITS_CAPTURE_DIR` (default `/tmp`). `CreditsVerificationStoryTests` checks that
`credits_story.ink.json` matches its source.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/credits-verification.tscn
godot --headless --path . tests/godot/credits-verification.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `CREDITS VERIFICATION PASSED` and exits with code 0. One warning is expected: the fixture's entry without a name.

## Options verification

`options-verification.tscn` checks the game's options ([options.md](../../src/options/docs/options.md)): the
`GameOptions` autoload and its defaults, the owner's answers on setup, on request and to a change, a change clamped,
saved and read back by a new owner, a change that cannot be saved, the options file's categories and value types, and
the audio buses' volumes set by the `AudioVolumes` autoload.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/options-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `OPTIONS VERIFICATION PASSED`.

## Menu verification

`menu-verification.tscn` checks the options screen ([options.md](../../src/options/docs/options.md#the-options-screen))
against a real `GameOptionsNode` saving to `user://menu-verification.cfg` and a real `AudioVolumesNode`, wired by a
small bus of its own so the game's autoloads and the player's options file are left alone: the volumes shown, the
focus on opening, a slider moved (asked for once, saved, set on its bus), a change from elsewhere moving a slider
without a new request, `Left`/`Right` stepping a focused slider once per push, `Up`/`Down`, `Left`/`Right`, Tab and Shift+Tab keeping the
focus inside the screen, also with buttons behind it and over the real start menu,
and `ui_cancel` and Back closing it. It then checks the pause menu ([pause-menu.md](../../src/menu/docs/pause-menu.md))
with real Esc key and controller button events: pausing and resuming with Esc and the Options button, B and Resume
resuming, the game not processing while paused and getting its focus back, Esc on the options screen going back to the
menu while the Options button resumes, and Exit asking for the start menu and staying paused until the menu leaves the
tree. Last it follows every scene's dependencies and fails on a loop, or if the pause menu, the options screen or the
credits (`credits.tscn`, `credits_screen.tscn`) reach a game scene.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/menu-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `MENU VERIFICATION PASSED`.

## Dialog pace verification

`dialog-pace-verification.tscn` drives a real dialog column and advance with simulated Enter presses and clicks
([dialog-view.md](../../src/dialog/docs/dialog-view.md#hurrying-and-fast-forward)). It checks the reading speed from
the text options, also changed mid-line; a tap or click that shows a line whole, and a second one in the pause that
answers it; a hold that fast-forwards and stops when let go; choices shown during a hold that take the focus only once
it is let go; an advance that does nothing while the dialog is not in use; and the debug skip, which shows lines at
once, picks the first choice and stops at the hand-off and at the end. Run it with direct and with deferred
connections:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/dialog-pace-verification.tscn
godot --headless --path . tests/godot/dialog-pace-verification.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `DIALOG PACE VERIFICATION PASSED`.

## Skip verification

`skip-verification.tscn` plays the debug skip through the real main scene and city map. It imports
`skip_story.ink.json`, presses Tab on the first line, and checks that the dialog runs on to the mission on the map at
once, picking the first of the choices on the way, with every line still read by the story
([dialog-view.md](../../src/dialog/docs/dialog-view.md#debug-skip)). It then picks the mission and presses Tab in the
drive. The drive must end at once as an arrival does, on time and published as `DriveSkippedEvent` before its finish,
and the story must go on back on the map ([driving.md](../../src/driving/docs/driving.md#debug-skip)). `skip_story.ink.json` is the export of
`skip_story.ink`, and a domain test checks that they match.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/skip-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `SKIP VERIFICATION PASSED`.

## Deadline verification

`deadline-verification.tscn` plays a drive's deadline through the real main scene and driving scene, on a 3 km drive
with a 3 s limit ([driving.md](../../src/driving/docs/driving.md#how-it-works), *Race outcome*). It checks that:
- once the time runs out the race fails (the clock, the arrival and the drive result agree), FAILURE shows with Restart
  focused and COMPLETED does not, the pause menu is locked, and the simulation slows to a pause without a fade;
- in the failed drive, Esc pauses nothing, Tab skips nothing, and the bike crossing the finish neither finishes nor
  arrives; nothing changes the scene, and the story is told no outcome;
- Restart, pressed twice, asks once for the driving scene with the same `DriveRequestedEvent`, and the drive starts
  over at full speed with a pause menu that opens again;
- that drive, skipped in time, finishes with the deadline met: COMPLETED shows without the failure's buttons, it arrives
  once, its time never runs out, and it goes on to the start menu at full speed;
- in a second failed drive, Exit to main menu asks for the start menu, which comes, at full speed.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/deadline-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `DEADLINE VERIFICATION PASSED`.

## Voice Lines editor verification

`voice-lines-editor-verification.tscn` checks the Voice Lines editor plugin
([voice-lines.md](../../src/voice/docs/voice-lines.md)) in the editor. It first exports the default canonical campaign
to `/tmp/voice-lines-verification/campaign/`, checks dialogue from chapters one through three and their source paths,
and confirms that `barks.ink` is excluded. It also exports every line of the principals to
`/tmp/voice-lines-verification/campaign/dialogue/` and checks there is one sheet per principal, that a paragraph with two
quotes gives two rows, and that a line in a stitch is located by knot and stitch. The campaign's report must list every
principal's barks as **OK** (registered and recorded) and none as **Missing bark** or **Missing file**. Source-scanner tests
verify that chapter four's files are included too.

It reloads the plugin with the legacy cover-up root and checks that it is migrated on disk, then reloads it with a
custom bark-test root and checks that the custom choice is preserved. It exports that story to
`/tmp/voice-lines-verification/` and retains the diagnostic checks: missing barks (`mild_surprise`, and the placeholder
`bye` and `hiyah`, which only the Reporter has now), dynamic tags and exclusion of unused barks. It restores the settings and
prints `VOICE LINES EDITOR VERIFICATION PASSED`. With a display, it also saves `va-lines.png` and `integration.png`;
headless runs skip only those captures.

The bark clips are in Git LFS; pull them first (`git lfs pull --include="content/characters/**"`), or every bark reads as
a missing file.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --editor --path . tests/godot/voice-lines-editor-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

## Canonical campaign verification

`campaign-verification.tscn` opens the actual city map without importing a substitute story. It plays all four
chapters of `content/stories/story/story.json`, chooses conversations and deliveries on the map, drives to Power
Substation and the Civic Registrar, and resumes the campaign after each of nine missions. Debug skip advances dialogue and finishes drives;
each chapter title screen still waits for its actual animation. It checks chapter order and titles, that no power
tracking or power-shift screen runs, that mission locations have road routes, and that the courier ends at the Garage.
The campaign is saved at every map hub, as in the game ([save-game.md](../../src/savegame/docs/save-game.md)), into
`user://campaign-verification-save.json`, so the player's save is left alone.

Domain tests cover alternative client routes, chapter-one delivery decisions and visit-state persistence.

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . --max-fps 120 tests/godot/campaign-verification.tscn
godot --headless --path . --max-fps 120 tests/godot/campaign-verification.tscn -- --deferred
dotnet build InteractiveFiction.csproj -m:1
```

Success prints `CAMPAIGN VERIFICATION PASSED`. The deferred pass changes the instantiated scenes' persisted,
unbound signal connections to deferred delivery, including dialogue and driving adapters. Bound animation calls
remain as authored. Each run records the real bus events in telemetry for diagnosis.

## Dialog cast verification

`tests/godot/dialog-cast-verification.tscn` shows the dialogue cast with the city map's settings (the character
registry and `scenes/dialog/cast_member.tscn`) on a 1000×600 stage, one, two and then three characters. It checks that
each stands in their slot (at most 30% of the width, and the width split between them), that those who stay move to
a new slot over 0.6 s, that the speaker grows out of their slot (to 40% at most) in front of the others over 0.3 s
without moving them, that each sprite is fitted into its slot, centred, with its feet on the bottom edge and its
aspect kept, that listeners are tinted, and that a member who leaves keeps their slot until gone and one who comes
back while leaving stays. Explicit position checks also verify that Mechanic alone starts right, both speaking and
during narration, Red joins on the left without moving Mechanic's listener slot, Mechanic stays right after Red
finishes fading out, and Red alone starts left. It runs headless:

```sh
dotnet build InteractiveFiction.csproj -m:1 -p:RunGodotVerification=true
godot --headless --path . tests/godot/dialog-cast-verification.tscn
dotnet build InteractiveFiction.csproj -m:1
```

With a display (`xvfb-run -a -s "-screen 0 1000x600x24" godot --path . --resolution 1000x600 …`) it also saves a
screenshot of each step to the folder given with `-- --out=` (by default `/tmp/dialog-cast`). Success prints
`DIALOG CAST VERIFICATION PASSED`.
