# Detours

A drive's route splits now and then. The four lanes divide in two: the two nearest the camera bend off towards
screen down, the two furthest towards screen up. One fork stays on the route; the other is a **detour**. The nav
display in the bottom corner opposite the speedometer shows the next split's lanes, the correct fork's marked, and how
far it is, so the player sees both that the road splits and which way to go.

A detour adds `DetourLength` (1 km) to the route. At its end the road splits again: one fork merges back onto the main
route, and the other is another detour. This goes on for as long as the player keeps taking the wrong fork. Once back
on the main route, the drive carries on to the main route's next split, as if the first one had been taken the right
way. Each fork joins up again on its outer side, away from the other fork. It either **widens** back to four lanes, or
**merges** with another two-lane road whose traffic comes in with it. On a detour, the fork back to the main route
always merges: the road it merges with is the main route.

## How it works

| Part | Model (`models/`, pure, tested) | Node (`nodes/`) |
| --- | --- | --- |
| Where the route splits | `RoutePlan`, `PlannedSplit`, `RoutePlanner`, `SplitSettings` | — |
| How far along the route the bike is | `RouteProgress`, `ForkTaken` | `DrivingNode` |
| The road as far as it is built | `RouteNetwork`, `RoadSection`, `Fork`, `LaneLink`, `RoadFrame` | — |
| Building it as the bike goes | `RouteGenerator`, `JunctionSettings` | `DrivingNode` |
| What the road is drawn from | `RoadPiece`, `PieceGeometry`, `Taper` | `HighwayNode` |
| Traffic through splits and merges | `TrafficRoad`, `TrafficTrack` | `CarSpawnerNode`, `TrafficNode` |
| The nav display ([driving.md](driving.md#how-it-works)) | `RouteNavigation`, `NavGuidance` | `NavigationNode`, `NavIconsNode`, `NavLaneNode`, `NavSpinnerNode` |
| The chevrons on the correct lanes (no longer in the scene) | `LaneGuide`, `GuidanceSettings` | `LaneGuideNode`, `lane_guide.gdshader` |
| Telemetry | — | `ForkTakenEvent` |

**The plan.** A `RoutePlan` says how long the main route is, where it splits and which fork stays on it, and how long
a detour is. It is all the road needs to know about the route. Its distances are full-width road only. For now
`RoutePlanner.Evenly` makes it from what the drive is asked for, its distance and its number of forks: the forks divide
the distance into equal stretches (with the default 3000 m and 2 forks, one at 1 km and one at 2 km), and the drive's
seed picks which fork of each is correct (`DriveSeedPart.Forks`). None is ever left out. Later the route on the city
map supplies the plan (`Drive.Generate(settings, direction, plan)`); a plan given that way drops splits closer together
than the road needs (`JunctionSettings.MinGap`). A highway with an odd number of lanes never splits.

**Junctions come on top.** A junction, a fork's branch and, when it widens, the widening after it, is not part of the
distance. How long it is follows from the road built, so `Drive.Take` measures the branch taken and `RouteProgress`
adds it (`Junctions`): the next split, and the target, move back by it, just as a detour moves them back by
`DetourLength`. Through a junction the distance left (`Remaining`) holds still, from where the road splits to where the
branch taken is full width again (`JunctionEnd`).

**Which branch the bike is on.** Up to the nose both branches share one surface, so the bike can change from one to
the other. Every node that follows the bike finds it on the road with `RouteNetwork.Locate`, starting from where it
last was. That search covers the section it was on, the ones either side, and the ones alongside it, such as the
other branch of the same split. So a bike that changes branch before the nose is found on the one it changed to, and
it takes that fork.

**Path distance.** Every distance along a drive is a path distance: how far along the road the bike has ridden from
where it starts, whichever forks it took. `RouteProgress` follows the bike along the plan. The next split is always the
plan's next split, at its main-route distance plus every detour taken so far. A wrong fork adds the detour length to
the target, so the distance left jumps up by a kilometre. A detour's own split comes exactly a detour length after the
split it left, with the same fork correct, and taking that fork carries on as if the first split had been taken the
right way. The bike's `Moved` signal carries its path distance.

**Built as the bike goes.** The road is never built in one go, because detours can repeat without end. `RouteGenerator`
always builds it up to and through the next split: both branches, and how each joins up again. `DrivingNode` owns the
drive. It follows the bike (`OnBikeMoved`), and once the bike is past a branch's nose, where the branches' walls meet,
it has taken that fork for good:
1. The generator closes off the other branch at its end, out of sight.
2. It builds on from the branch taken, through the next split.
3. It drops the road more than 400 m behind the branch's nose.
4. `DrivingNode` publishes `ForkTakenEvent` and hands the changed drive on with `RouteChanged`.

The same route, settings and forks always give the same road. That is also why the road is dropped behind the nose
rather than behind the bike: it is the same however the bike gets there.

**Worked out ahead.** Building the road on past a fork is a kilometre or more of road, its towers and its walls. Done
all at once, it held up the frame the fork was taken in for long enough to show as a jolt ([fork-jolt.md](fork-jolt.md)).
So it is worked out ahead instead. Both of a split's outcomes are known as soon as it is built (`Drive.Outcomes`,
`ForkOutcomes`), a split before the bike gets there:
- `DrivingNode` works both out off the main thread, and hands the work on with the drive (`DriveDto.Outcomes`).
- `SkylineNode` lays out the towers, and `HighwayNode` the road's geometry, for both, off the main thread too.
- Taking the fork picks one. The drive handed on is the very `Drive` of the side taken, so each part finds its own
  work by reference.
- The highway then adds its new stretches `StretchesPerFrame` (3) a frame, in the order the journey drives them. The
  road built on starts at the end of the branch, about 210 m ahead of the bike.
- If the bike passes the nose before the outcomes are worked out, it rides on, and the fork is taken once they are.
  If a part's work ahead is not done, or does not match, it works the road out off the main thread then.

**The start is a fork taken.** The scene opens with only the road the bike starts on (`Drive.Opening`, revision 0),
built at once. The road through the first split comes straight after, with `RouteChanged`, the way the road built on
comes when the bike takes a fork. It is worked out off the main thread and built over the first frames, while the bike
pulls away, about a kilometre from the split. So the code a fork runs has already run once by the first fork, which
costs what any other does, and loading the scene builds less. A skyline lined in two steps like this stands exactly
the towers it stands lined at once. A trunk is lined past its end only where it is closed across it, at the target,
so the start's trunk is not taken for the end of the road.

Each part takes in the revisions in the order they come (`SerialWork`), so a later one always builds on what the one
before left. The work ahead never captures a node, so a scene freed while it runs is not kept alive.

**Sections and pieces.** The road is made of sections:
- a full-width **trunk** between a join and the next split;
- the two **branches** of a split, each half as wide;
- **feeders**, the roads that merge in.

Sections are what drives on the road: each has a spine, its lanes and its path start. Every spine still runs towards
screen right (`RoadFrame` counts from the end the journey enters), so both directions of travel work alike. The section
the drive starts on is the highway of a drive that never splits. Every other section carries on from the one before it,
in exactly its direction, so they meet without a crack.

Pieces are what the road is drawn from: surfaces, walls, lines and the walls across a dead end. Their edges ease in and
out with `Taper`s. Up to the nose, the two branches share one surface between the outer walls. Past it, each has its
own walls, and the inner ones meet at the nose. There they close in on a rounded end, a half round across the start of
both walls, as tall as them and from the inner face of one to the other's (`NoseElement`). It is part of the walls,
so it is drawn and solid like them: a bike that runs into it anywhere but dead centre glances off into one branch or
the other, rather than stopping against the walls' flat ends. A merge is the mirror of a split. A widening is a one-sided taper.

**The branches.** Both branches are laid out around a frame that carries on from the trunk. They start side by side,
exactly where their lanes were, and ease apart over `BranchLength` (250 m) until they are `Spread` (90 m) further apart.
By then the fork not taken is long out of the camera's sight, and so is the start of a road that merges in: tests check
both against the camera's view.

**Traffic.** Every lane is part of a track: the one line of lanes it carries on from and into, through every section.
Tracks never branch:
- at a split, each lane goes onto one branch;
- at a merge, each lane, the branch's or the merging road's, goes into one lane of the trunk;
- a lane that opens up, or a road that merges in, starts a new track.

Each track keeps one speed all along, so its traffic never runs into itself. Its formation is laid out in path
distances, as a lane's was on a plain highway. Cars follow their track onto the branch of their lane, and the merging
road's cars come in with it. A car only changes into the lane beside it in the same section, for the whole change, and
never into a lane before it has opened. A lane that opens up gets no cars from its formation where it opens, since
they would appear out of nowhere in plain sight: its cars are those that change into it, and those that come into the
window around the bike from its edge. On a road that never splits, every lane is a track of its own, as before.

**The nav display.** The panel in the bottom corner opposite the speedometer shows the plan's next split from the
first frame on: one arrow per lane, pointing the way the drive runs, top to bottom, the far fork's first, the correct fork's white and the detour's grey, and how far the
split is. It keeps showing a split, without a distance, until the bike comes out of the leg of the fork it took (the
end of the branch, `RouteNavigation.LastLeg`). Out of a correct fork it goes straight on to the next split, or to the
finish and how far the target is once no split is left. Out of a wrong fork it reroutes first, showing only a spinner,
for 3 s or 1 km, whichever comes first, and never past the next split; then it shows the detour's own split. See
[driving.md](driving.md#how-it-works).

**The chevrons.** The nav display replaced the chevrons: `LaneGuideNode` is no longer in `driving.tscn`, but its code
stays for now. Added to a scene, it lays a row of chevrons on each correct lane of the open split, pointing the way to
go:
- on the correct half of the trunk, from `Lead` (400 m) before the split;
- round with the correct branch where the branches part;
- `Follow` (40 m) on into the branch.

A chevron stands every `Spacing` (12 m) of path distance, so the rows run on evenly from one stretch of road to the
next. Each is `Length` (3 m) from its tails to its tip, `Width` (0.6) of a lane across, with arms `Stroke` (0.9 m)
thick. The chevrons lie just above the road and below its lines.

A pulse runs through the chevrons' fill along the rows towards the split, from `LowColor` to `HighColor` and back. The
alpha of each colour is how opaque the fill is at that point of the pulse. The crests are `WaveLength` (48 m) apart and
pass every chevron once a `Period` (0.8 s); with a `WaveLength` of 0 every chevron pulses together. The outline,
`OutlineWidth` (0.15 m) wide, does not pulse: it stays `OutlineColor`. `lane_guide.gdshader` draws the pulse from each
chevron's path distance, as `LaneGuide.Pulse` works it out, and the outline from how far each point of an arm is from
the arm's tail end, front and back edges (`ChevronEdges`), at `Energy` (1.5), so the scene's glow blooms the bright
part. Where the two arms meet there is no outline.

The chevrons show once the bike is within their lead. They stay, whichever fork the bike takes, until the bike is
further past their end than the camera shows behind it on the widest screen (`LaneGuide.OutOfSight`); then they are
freed. The next split's chevrons are laid as soon as its road is built.

**The scenery.** The skyline lines every section like a highway of its own, as wide as it is. The city goes on past
the ends no road will ever lead on from: the start of the drive, the start of a road merging in, and the end past the
target. A branch or a road merging in is not lined past its end, because the road it joins is only built once the bike
takes its fork. A tower that would stand on another road, or too close to another section's tower, is left out. A
tower already standing that a newly built road runs through is taken away; it stands around the join, well ahead of
the bike and out of sight. Gantries span the full-width stretches only, clear of lanes still opening. As the road is built on,
everything already standing stays where it stood.

**Telemetry.** Every fork taken is a `ForkTakenEvent` on the bus. It records:
- which split it was, and how many detours deep the bike was;
- which fork it took, and whether that was the correct one;
- how much it added;
- the path distance, and the distance left from there.

Taking a fork builds a lot of road at once, so how long that takes is on the bus too. Every part that takes in the
changed road publishes a `RouteChangeAppliedEvent`, with its name, the road's revision and how many
milliseconds it took. Each part includes whatever it hands on through synchronous connections:
- `Take`: taking the fork, from its outcomes worked out ahead (`DrivingNode`);
- `RouteChanged`: every part connected to it, all together (with the scene's synchronous connections);
- `Highway.Cached` or `Highway.Waited`: dropping the road behind and queuing the stretches built on, from geometry
  worked out ahead or not (`Waited` includes the wait for the work off the main thread, which holds no frame up); then
  `Highway.Stretches` for every frame that adds some;
- `Skyline.Layout.Cached` or `Skyline.Layout.Waited`, and `Skyline.Draw` (the drawer placing every tower again);
- `Gantries.Layout` (where every gantry stands) and `Gantries.Place` (every gantry's multimeshes, solids and signs placed
  again);
- `Traffic.Road` (the traffic's road) and `LaneGuide` (the next split's chevrons).

Parts ending in `.Background` ran off the main thread and held nothing up: `Outcomes.Background` (both outcomes of
the split), `Highway.Geometry.Background` and `Skyline.Layout.Background`.

`DrivingNode` also publishes a `FrameHitchEvent` for every frame of the drive that runs more than one physics step,
or that is longer than two physics steps. The bike, the camera and the traffic move once a physics step, so such a
frame shows as everything jumping forward at once. It records:
- the frame's wall time and its physics steps;
- the engine's own process and physics time;
- how long the .NET garbage collector paused the game, and how many full collections it ran;
- the road's revision and the bike's path distance, to lay it next to the fork taken.

See [fork-jolt.md](fork-jolt.md) for what these showed.

## Tuning

How often the route splits is what the drive is asked for (`Forks`, see [driving.md](driving.md#tuning)). How long a
detour is, in full-width road, is under *Splits* in `content/driving/driving.tres` (`DrivingResource`): `DetourLength`.

How the road splits and joins is under *Junctions*:
- `BranchLength` and `BranchSpread`: how far the forks run, and how far apart they end.
- `FeederLength`: how far a road merging in runs alongside.
- `WidenLength`: how long a widening takes.
- `MergeChance`: how often a fork merges rather than widens.
- `SplitApproach`: the straight full-width stretch before every split, at least, in a plan given explicitly (the city
  map's, later); the forks a drive is asked for are spread evenly whatever it is.

Which fork of each split is correct, and how each joins up again, follow from the drive's seed
(`DriveSeedPart.Forks` and `DriveSeedPart.Junction`; see [driving.md](driving.md)); where the splits come does not.

How far past the nose the camera eases from between the branches onto the one taken is `ForkRelease`, under *Camera*.

The chevrons' look (`LowColor`, `HighColor`, `OutlineColor`, `OutlineWidth`, `Energy`), shape (`Spacing`, `ChevronLength`, `ChevronWidth`, `Stroke`)
and timing (`Lead`, `Follow`, `Period`, `WaveLength`) are on the `LaneGuide` node, wherever one is added. Keep
`SplitApproach` at least its `Lead`, so the chevrons start on a straight stretch.

## Scene hookup

`scenes/driving/driving.tscn` is wired as follows, on top of [the driving hookup](driving.md#scene-hookup); a new driving scene
needs the same. Every connection may be deferred.

1. Under the `Driving` root, add a child `Navigation`, an instance of `scenes/navigation.tscn`
   ([driving.md](driving.md#scene-hookup), step 18).
2. Connect `Driving.Prepared(drive)` → `Navigation.OnPrepared`.
3. Connect `Driving.RouteChanged(drive)` → `OnRouteChanged` of `Highway`, `Gantries`, `Bike`, `CarSpawner`, `Camera`,
   `Skyline`, `RemainingDistance`, `Arrival`, `DriveClock` and `Navigation`.
4. Connect `Bike.Moved(position, distance)` → `Driving.OnBikeMoved` and `Navigation.OnBikeMoved`.

Without step 4 the road is never built on: it ends where the branch the bike rides ends. Without step 3 the parts
of the scene keep the road as it was, and the nav display keeps showing the split behind. `tests/godot/detour-verification.tscn` checks the scene is wired this way and
rides a detour through it ([README](../../../tests/godot/README.md)).
