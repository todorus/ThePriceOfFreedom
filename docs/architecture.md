## Architecture Rules

Godot 4.7 mono project with C# 12.0, .NET 8.0, and the following architecture and workflow rules.

### Multi-commit work (MANDATORY)

When a task spans more than one commit, push each commit as soon as it
is done — do not batch them and push the whole series at the end. Open
the PR (as draft) on the first commit and push every subsequent commit
to that same branch the moment it lands. This keeps CI feedback,
review, and rollback cheap per commit instead of per series.

---

### Verification over speculation
Domain models require unit test coverage. Verify that it works.

The event bus generates telemetry data for every session. When a tester reports something, do not
just go through the code and assume the problem. Prove that the problem exists through telemetry.
This can be done with the existing telemetry, and if that is insufficient to prove it, telemetry needs
to be added.

#### Tests use fixtures, not game content (MANDATORY)
A test verifies logic against data it owns. Adding, swapping or editing an asset in `content/` or `Assets/` must
never break a logic test.

- **Logic tests build their own input.** A unit test or Godot verification scene gets its stories, characters,
  tracks, options and other resources from fixtures it owns: builders in the test project's `support/` folder
  (e.g. `WorldBuilder`, `StoryCompiler`), or small fixture files next to the test (`tests/<project>/<feature>/fixtures/`,
  `tests/godot/fixtures/`), the way `tests/godot/*_story.ink` already does. Never load `res://content/…` or
  `res://Assets/…` and never copy `content/` into a test project's output to check how code behaves.
- **Content checks are a separate, named kind of test.** A test may read the shipped content only to validate it
  (every reference resolves, every export matches its source, every tag is well formed). Name it after what it
  validates (e.g. `CampaignContentTests`), keep it apart from the logic tests, and assert invariants that any
  valid content satisfies, never an inventory or a position: no "exactly these four tracks", no `file.ink:27`, no
  "music starts at 0.7" read from `game_options.tres`.
- **Defaults are tested where they are defined.** A default that lives in code (e.g. `AudioOptions.Default`) is
  tested in code. A default that a designer sets in a `.tres` is the designer's, and no test pins it.
- **A test that fails on a content change is the bug.** Fix it by giving the test a fixture or loosening it to an
  invariant, not by editing the test to match the new content.

Existing tests under `tests/InteractiveFiction.Domain.Tests/{story,voice,music}/` and several `tests/godot/`
scenes still read real content, and they will be migrated to this rule.

---

### Signals (MANDATORY)
Always prefer **signals** over:
- `[Export]` variables
- Direct node references (this includes `GetNode` and `FindChild`)

Example:
- Emit `Texture2D` → UI listens → applies to `TextureRect`

Goal:
- Loose coupling
- Designer-driven wiring

#### Deferred signals must be safe (MANDATORY)

Every signal-based interaction must remain correct when its scene connection is deferred. Changing a
connection from deferred to synchronous is not an acceptable way to repair ordering behavior: if
correctness depends on the receiver running before the emitter continues, the two classes are coupled
through an implicit call stack despite communicating through a signal.

In particular, an emitter must never:

- emit a command or validation request and then continue as though the receiver has already handled it;
- inspect local state immediately after emission to infer the receiver's answer;
- mutate, replace, free, or terminally complete the subject of a request before its result arrives.

Use an explicit asynchronous request/result protocol instead:

1. The requester enters a waiting state and emits a request carrying a stable correlation id.
2. The authority processes the request without exposing its private rules to the requester.
3. The authority emits exactly one accepted/rejected (or equivalent resolved-outcome) result carrying
   the same correlation id.
4. The requester verifies that the result still belongs to its active operation before continuing.
5. Cancellation invalidates the waiting operation; a late result is ignored safely.

This rule exposes missing coordination rather than a signal-system race. A deferred failure means the
protocol has not represented an intermediate state or terminal result explicitly enough. Add that state
and result contract instead of relying on connection order, callback timing, or synchronous delivery.

The scene switcher's handshake with the event bus is an example of this protocol (see
[scene-switching.md](../addons/blipsblops/scenes/docs/scene-switching.md)).

---

### Scene Editing (FORBIDDEN)
Never:
- Modify scenes
- Assume node hierarchies

Instead:
- Provide **explicit hookup instructions**:
    - Node name
    - Signal to connect
    - Target method

Creating a new scene is allowed. Just not to modify one.

---

### Scene nodes over scripted instantiation
Prefer placing nodes in a scene over creating them in a script (`new SomeNode()` followed by `AddChild`). A node in
the scene can be inspected and tweaked by a designer in the editor, and the scene tree shows every node that will
always exist at runtime instead of hiding some behind code.

- A node that is always present belongs in the scene. The script reaches it through the usual hookup (see
  [Signals](#signals-mandatory)), not by constructing it.
- Instantiating or modifying nodes from code is only for when it is appropriate: the number or type of nodes depends
  on runtime data, or a property genuinely changes at runtime. Instantiate from a designer-injected
  `[Export] PackedScene` (see [List nodes](#list-nodes-mandatory)), never from a node built up in code.
- Code must never be used to get around [Scene Editing](#scene-editing-forbidden). Creating, reparenting,
  configuring or rewiring nodes from a script that belong in a scene is editing that scene, just out of sight. When a
  change needs a node in an existing scene, or a different setting or connection on one, create a new scene if that
  fits, or give explicit hookup instructions (node type, name, parent, settings, signal connections) for the designer
  to apply.

---

### List nodes (MANDATORY)
A control that shows a list of entries (icons, buttons, rows, cards, …) is a *list node*. A list node:

- **Extends `Container`**, not a concrete container such as `VBoxContainer`. Godot attaches a script to any node whose
  type derives from the script's base, so the designer can put the same list node on an `HBoxContainer`,
  `VBoxContainer`, `GridContainer`, `FlowContainer` or any other container. Laying the entries out is the container's
  job, never the list node's.
- **Defines its entries as `[Export] PackedScene` fields.** One scene per entry type. A list whose entries come in
  several types (e.g. a lane and a finish) exports one scene per type and picks the scene per item, so each type's
  implementation is injected by the designer too. The list node never builds an entry in code.
- **Only syncs children and data.** Its single responsibility is to keep the number, order and type of its direct
  children in line with the data it is handed, and to hand each entry its data. It reuses a child whose scene is
  unchanged at that index and replaces or removes the rest: `ContainerExt.SyncChildren`
  (`addons/blipsblops/util/`) does this. It never sets an entry's texture, size, colour, flags or layout, and knows
  nothing below its direct children.
- **Hands data through a contract it declares.** An entry type that takes data has an interface next to the list
  node (e.g. `INavLaneEntry.ShowLane(bool correct)`) that the root of its scene implements. The list node knows the
  hierarchy and where data goes; how an entry presents its data is up to the entry. An entry type without data
  (e.g. a fixed icon) needs no contract and may be a plain scene without a script.

The data reaches the list node as usual: by a signal, through a `dto/` carrier when it is not a Godot type. The entry
scenes are the one sanctioned `[Export]` in this pattern: they are definitions the designer injects, not references to
other nodes, so they do not break [Signals](#signals-mandatory).

Example: `NavIconsNode` (`src/driving/nodes/`) shows a `Lane` scene per lane, handing each whether it is correct,
or a single `Finish` scene once no split is left.

---

### Resource folders (MANDATORY)
The game's own resources (scenes' data, characters, stories, music, UI) live in `content/`. Third-party packs keep
the folder they ship in, such as `Assets/` for the Synty packs, whose files refer to `res://Assets/…`.

Never add a folder whose name differs from a sibling's only in case (`Assets/` beside `assets/`). On Windows' and
macOS' case-insensitive disks Git checks both out into one folder, the editor then stores every file under that
folder's name, and an exported game, which looks paths up case-sensitively, no longer finds the resources referenced
by the other spelling.

---

### Domain Folder Structure (MANDATORY)
Each feature is a folder under `src/[feature]/`. Within each feature folder:

```
[feature]/
├── authoring/      ← Resource classes for editor configuration ([Export], ToX())
├── commands/       ← ICommand implementations that mutate domain state
├── events/         ← IDomainEvent records carried by the event bus
├── dto/            ← GodotObject wrappers for intra-scene data carriers
├── docs/           ← Markdown documentation for this feature
├── nodes/          ← Adapter nodes that connect domain to presentation
└── models/         ← Runtime domain models (pure C# classes)
```

Rules:
- **authoring/**: Only `Resource` subclasses with `[Export]` fields and `ToX()` conversion methods
- **events/**: Only pure C# records implementing `IDomainEvent` — no Godot dependencies. Used as the `Value` of a `DomainEventDto` on the bus
- **dto/**: Only `GodotObject` subclasses used as **internal data carriers** between an adapter node and its child UI inside a single scene — never as the payload of a cross-feature signal. Cross-feature transfer goes through events/
- **nodes/**: Only `Node` subclasses that serve as adapters between domain and presentation (e.g. read domain data, publish/consume domain events)
- **models/**: Only pure C# classes that represent runtime domain models, with no Godot dependencies. Models with an identifier implement `IIdentifiable<TId>`
- **docs/**: Only Markdown documentation specific to the feature: design notes, how-tos, scene hookup instructions and implementation plans. Documentation that spans several features stays in the top-level `docs/`, alongside this document and `game-design.md`

`src/*/models/` compiles into `InteractiveFiction.Domain`, a plain .NET assembly without Godot. Everything else
under `src/` compiles into the Godot game assembly. See [Project structure](#project-structure-mandatory).

---

### Authoring Resources (MANDATORY)
A `Resource` in `authoring/` exists to let a designer hand-tune a value in the Inspector and persist it as `.tres`. Five rules:

1. **Group `[Export]` fields with `[ExportCategory("…")]`.** Categories should match the runtime grouping (e.g. a `CharacterResource` carries `[ExportCategory("Identity")]` and `[ExportCategory("Attributes")]`, and `ToCharacter()` builds a runtime `Character` whose `Attributes` object mirrors that category).
2. **`To<RuntimeType>()` conversion is the only way out.** Adapter nodes call it once and forget the resource — runtime code never holds a `Resource` reference past initialization.
3. **Designer-authored ids default to a fresh GUID.** When a runtime model has an `IIdentifiable` id and the resource exposes it as `[Export] string Id`, seed `Id = Guid.NewGuid().ToString()` in the resource's parameterless constructor. New `.tres` files auto-fill; the designer can overwrite the value to anything else (e.g. a stable hand-picked id like `"hero"`); loaded `.tres` files keep their saved value because property deserialization runs after the constructor.
4. **Refer to other authored models by their `Resource`, not their typed id.** When an authoring resource or a presenter node needs to point at another authored model, the `[Export]` slot is typed as that model's `Resource` (e.g. `[Export] TeamResource Team`, `[Export] Array<ItemResource> Items`) so the designer drops the `.tres` directly. Runtime code reads `resource.Id` to build the matching typed id (e.g. `new TeamId(Team.Id)`) and from then on works with ids only — runtime models cross-reference by id, never by `Resource`.
5. **Every `[Export]` emits `Changed`, and the class is `[Tool]`.** Godot only raises `Resource.Changed` when something calls `EmitChanged()`; an auto-property setter does not. A resource whose properties are silent cannot be observed, so any `[Tool]` node previewing it goes stale until the scene is reopened. Back each `[Export]` with a field and emit from the setter, and mark the class `[Tool]` so those setters actually run in the editor:

    ```csharp
    private Vector3I _size = Vector3I.One;

    [Export]
    public Vector3I Size
    {
        get => _size;
        set
        {
            if (_size == value)
                return;
            _size = value;
            EmitChanged();
        }
    }
    ```

    Guard on equality so an unchanged write does not force a rebuild — `==` for value types and strings, `ReferenceEquals` for resource references. **Exception: `Array<T>` exports emit unconditionally.** Resizing an array in the Inspector can write back the same instance it was handed, so a reference guard would swallow the change.

    Observers subscribe per resource, and `Changed` does not bubble: a nested resource's edit raises `Changed` on that resource only, never on its holder. An observer that cares about a whole tree walks it and subscribes to every level, re-walking whenever one fires. Two edits this cannot deliver: mutating a `PackedScene`'s contents in another tab (only replacing the assigned scene emits), and any change while the resource is not observed.

#### Polymorphic resources (multiple impls of one interface)
When a runtime interface (`IRequirement`, `IEffect`, …) has multiple implementations the designer should be able to mix and match, mirror that hierarchy in `authoring/`:

- One `abstract partial class FooResource : Resource` (no `[GlobalClass]`) declares any shared `[Export]` fields and an `abstract ToFoo()` method. It does **not** appear in the editor's create-resource menu.
- Each concrete implementation (`BarResource : FooResource`) is marked `[GlobalClass]` so the designer can pick it from the create menu, exports its own knobs, and overrides `ToFoo()` to construct the matching runtime record.
- Holders type their slot as `[Export] Godot.Collections.Array<FooResource>` — Godot accepts any concrete subclass.

Example: `RequirementResource` (abstract) with `ThresholdResource : RequirementResource` (concrete `[GlobalClass]`); an `OutcomeResource` exports `Array<RequirementResource> Requirements`.

---

### Domain Event Bus (MANDATORY)
All cross-feature communication — everything that conceptually says "something happened" or "do this thing" — flows through a single, centralized hub: the `EventBusNode`. Per-event Godot signals are forbidden.

The pieces live in `addons/blipsblops/eventbus/`:
1. **`IDomainEvent`** (`models/IDomainEvent.cs`) — pure C# marker interface for any event payload.
2. **`DomainEventDto`** (`dto/DomainEventDto.cs`) — `GodotObject` wrapper, the single payload type that travels through the bus and its signal:
    ```csharp
    public partial class DomainEventDto : GodotObject
    {
        public IDomainEvent Value { get; set; }
    }
    ```
3. **`IDomainEventPublisher`**, **`IDomainEventConsumer`** (module root, as they carry a `DomainEventDto`) and **`IBusParticipant`** (`models/`) — the interfaces a node implements to take part.
4. **`EventBusNode`** (`nodes/EventBusNode.cs`) — the hub node. Exposes:
    - `[Signal] DomainEvent(DomainEventDto dto)` — re-emitted for every published event
    - `OnDomainEvent(DomainEventDto dto)` — the entry point for producers; fans the event out to every consumer and re-emits `DomainEvent`
    - `Register(Node root)` / `Unregister(Node root)` — wire or unwire every participant in a subtree, answered by `Registered(root)` / `Unregistered(root)`

#### Producer pattern (writes events)
Any node that needs to publish a domain event:
1. Implements `IDomainEventPublisher`, exposing `public event Action<DomainEventDto>? EmitDomainEvent;`
2. Constructs the appropriate `IDomainEvent` record from `<feature>/events/`, wraps it in a `DomainEventDto`, and invokes `EmitDomainEvent`

#### Consumer pattern (reads events)
Any node that needs to react to domain events:
1. Implements `IDomainEventConsumer` with a single public `OnDomainEvent(DomainEventDto dto)` method that switches on `dto.Value`'s runtime type

The bus discovers publishers and consumers itself when their subtree is registered, so neither needs a
scene connection. A participant that must publish an initial event does so in `IBusParticipant.OnBusSetup`,
which the bus calls once the subtree is wired and every node's `_Ready` has run — not with `CallDeferred` guesses.

#### Where the bus lives
The only `EventBusNode` is in the main scene, `scenes/main.tscn`. Feature scenes carry no bus of their own: the main
scene's `SceneSwitcherNode` instantiates them on a `SceneChangeRequestedEvent` and hands each new
root to `EventBusNode.Register`, which wires the consumers and publishers in that subtree and answers
`Registered` once they are set up. Before freeing the outgoing scene it hands that root to
`EventBusNode.Unregister`, and waits for its `Unregistered` answer, so a freed node never receives an
event. Switching scenes is itself a domain event, so a new scene never needs its own bus (see
[scene-switching.md](../addons/blipsblops/scenes/docs/scene-switching.md)).

#### Why a hub
- One entry point and one fan-out mean producers and consumers never reference each other, and adding a new event never touches scenes — only the producer and the relevant consumer's `switch` need code changes
- Every event passes through one place, so telemetry observes the whole system: in debug builds the bus records every event to a per-session CSV under `res://telemetry/` (editor) or `user://telemetry/` (exports) through `addons/blipsblops/telemetry/`

#### Rules
- **No bespoke event signals.** Internal scene wiring (e.g. a `Clicked` signal for a parent presenter, a `PortraitChanged` to a `TextureRect`) is not a domain event and stays as a regular signal
- **No direct method calls between feature nodes.** Talk through events
- Events are **pure C# records** in `<feature>/events/`. They may reference `GodotObject` instances (e.g. `Texture2D`) but must not themselves derive from `GodotObject`
- Adapter nodes that need to mutate domain state publish a command request event; the node that owns that state runs the command and publishes the resulting change
- Models with identifiers implement `IIdentifiable<TId>` so the telemetry serializer can emit a compact id instead of the full object graph. Values that need a custom shape in telemetry implement `ITelemetrySerializable`

#### Inbound / outbound at a glance
- **Inbound** (node → domain): node builds an `IDomainEvent`, wraps it in a `DomainEventDto`, invokes `EmitDomainEvent` → `EventBusNode.OnDomainEvent`
- **Outbound** (domain → node): `EventBusNode` calls every consumer's `OnDomainEvent` and re-emits `DomainEvent`

---

### Domain Models Are Immutable (MANDATORY)
Runtime models under `src/[feature]/models/` are pure C# **records** with `init`-only or positional properties and `ImmutableList<T>` collections — never mutable classes with `get/set` properties or `List<T>` collections. Mutating an entity means producing a new one via `with { … }`; code that changes an entity returns the new instance, and the owner of the state swaps it in.

- Accumulator types are immutable: every `Add(...)` returns a **new** instance. Accumulator locals reassign — `sum = sum.Add(modifier);`. No `Changed` events.
- Systems change entities functionally and thread the changes back through their own state: `_state = _state.With(entity with { Field = newValue })`. No lookup/writer callback pairs; systems receive only a `publish` delegate and pure lookup functions for static data.
- Authoring `ToX()` methods build the entity's collections **before** the constructor call so the entity is fully populated at construction time. No "construct then `.Add()` to a mutable collection" pattern.

### Determinism
Domain code must not depend on Godot, wall-clock time, shared mutable state, or implicit random
sources. Randomness comes from an explicit seed carried by the request. This keeps domain logic
testable, reproducible from telemetry, and safe to run in the background or in parallel (e.g. AI search
with `addons/blipsblops/montecarlo/`).

---

### The game world (MANDATORY)
`GameWorld` (`src/world/models/`) holds every instance of every type in the game, such as all characters or all
locations. It knows no feature, and it must stay that way:

- It is built with the types it holds: `new GameWorld(typeof(Character), typeof(Location), …)`. The composition
  root, `GameWorldResource.ToGameWorld()`, decides that list and gathers every feature's validation.
- It is read and written only through `Get<T>(id)`, `Contains<T>(id)`, `GetAll<T>()` and `Set<T>(value)`, by the
  writer id (`IIdentifiable.Id`). `Set` returns a new world and replaces the instance with the same id in place.
- A request it cannot fulfil throws: `UnsupportedWorldTypeException` for a type it was not built for,
  `UnknownWorldIdException` for an id it does not hold.
- **Never add a member to `GameWorld` for a feature.** A feature that needs the world adds extension methods in
  its own `models/` folder (e.g. `CharacterWorldExtensions.LocationOf`), so features know the world, never the
  other way round. A new type the world must hold is added to the composition root's list.
- It holds the current time as a single `uint`: `Now` reads it, and `AdvanceTime(int)` returns a world where it
  has moved (never before 0). The world gives the count no meaning. Features that know the day turn it into a slot
  or a day (`DayConfiguration.SlotAt`, `DayAt`), so the world never learns about scheduling.
- Code that only knows a type at runtime, such as every type implementing a feature's interface, uses the
  non-generic `Holds(Type)`, `Contains(Type, id)`, `Get(Type, id)`, `GetAll(Type)` and `Set(IIdentifiable)`, which
  stores a value under its runtime type.

At runtime the world has one owner, `WorldStateNode` (`src/world/nodes/`, in the main scene). It keeps the latest
world and its revision in a `WorldLedger`. It publishes the world as `WorldStateChangedEvent` once it is built,
when asked with `WorldStateRequestedEvent`, and after each change. A change is a `WorldChangeRequestedEvent`
carrying the changed instances, how far time moved, and the revision they were made from. The owner merges it instance by instance and
answers with exactly one `WorldStateChangedEvent` (same request id) or `WorldChangeRejectedEvent`. Time moves by
the step count, so advances from several sources add up. Nothing is
locked: overwriting an instance that changed after the base revision still wins, and is reported with a
`WorldChangeConflictEvent` so it shows in telemetry.

---

### Story integrations (MANDATORY)
Ink stories read and change the world through external functions
([ink-integration.md](../src/story/docs/ink-integration.md)). The story feature (`src/story/`) knows no feature,
just as the world does not:

- **Each feature binds its own functions.** It implements `IStoryIntegration` in its own `models/` folder, next to
  its world extensions (e.g. `ItemStoryIntegration`), and a thin `StoryIntegrationNode` subclass in its `nodes/`
  folder that binds it whenever a `StoryLoadedEvent` arrives. Never add a feature's function to the story feature.
- **Reads go through `Query`, changes through `Change`.** A query reads the read's `GameWorld` and must not change
  anything, because ink may call it while looking ahead. A change takes the read's `WorldTransaction` and returns
  it with the changed instances; ink never runs it while looking ahead.
- **Directions are not changes.** What a story tells its view, such as a character entering or leaving the stage, is bound with
  `Direct`: it reads the read's `GameWorld`, returns an `IStoryDirection` record the feature defines, and never
  touches the world. The `StoryNode` publishes the directions as a `StoryDirectionsEvent` just before the line,
  choices or end they come with.
- **Integrations that need the day are given it.** An integration that turns the world's time into a slot (the
  clock, and the characters' functions about now) is constructed with a `DayConfiguration`, which its node exports.
  It does not read the day from the world.
- **One read is one transaction.** Every function called during one ink `Continue` shares the transaction, so a
  function sees the changes made earlier in the same read by any feature. The `StoryNode` commits the read's
  changes to the world's owner and publishes the line only once the owner has answered.
- **The story service answers story queries and runs story operations.** `StoryServiceNode` is an autoload
  (`StoryService`), so it outlives every scene, and the bus finds it like any other participant. It holds the
  story a writer imported from the start menu and hands it to a `StoryNode` that plays imported stories, through a
  request/answer pair of events. Loading the file runs off the main thread.
- **`StoryRuntime` is the one stateful model.** It wraps ink's own mutable story, so it is a class, not a record,
  and it is the exception to [Domain Models Are Immutable](#domain-models-are-immutable-mandatory). It holds a
  transaction only while a read runs; everything it hands out (`StoryRead`, `WorldTransaction`) is immutable.

---

### blipsblops library
`addons/blipsblops/` is the shared library this project is built on. Its modules:

| Module | Contents |
| --- | --- |
| `eventbus/` | The domain event bus described above. |
| `scenes/` | `SceneSwitcherNode`, `SceneChangeButtonNode` and the scene change events ([scene-switching.md](../addons/blipsblops/scenes/docs/scene-switching.md)). |
| `telemetry/` | Event serialization (pure, in `models/`; Godot values are written by `GodotTelemetryValueFormatter`) and the per-session CSV telemetry consumer. |
| `graphs/` | Weighted graphs, A*, Dijkstra and shortest-path trees (pure C#). |
| `influence/` | Influence maps and evaluators (pure C#). |
| `montecarlo/` | Monte Carlo tree search, sequential and parallel (pure C#). |
| `sampling/` | Blue-noise point sampling: variable-radius Poisson disks (pure C#). |
| `geometry/` | Turned rectangles and the blocks that stand on them (pure, in `models/`), and `BlocksNode`, which draws blocks in any material ([blocks.md](../addons/blipsblops/geometry/docs/blocks.md)). |
| `util/` | Node, container (incl. `SyncChildren` for [list nodes](#list-nodes-mandatory)) and mesh extensions, debug drawing, FPS counter, assignment and selection helpers, and controls that mirror left to right on cue (`MirroredPlacementNode`, `MirroredTextureNode`). |

Inside a module, `models/` is plain .NET and compiles into `BlipsAndBlops`; everything else may use Godot.
`graphs/`, `influence/`, `montecarlo/` and `sampling/` are pure algorithms and live entirely in `models/`.

The art pipeline is a separate addon, `addons/blipsblops_art_pipeline/`: an editor plugin that tracks each
art asset's production status in `.artmeta` sidecars ([art-pipeline.md](../addons/blipsblops_art_pipeline/docs/art-pipeline.md)).
It depends on nothing else in blipsblops.

The game's own editor plugins work the same way, but they live with their feature. `addons/<plugin>/` holds only
`plugin.cfg` and an empty entry script that subclasses the feature's `EditorPlugin`. The plugin's code is in the
feature's `nodes/` and `models/`:

- **City Map Editor**: `src/roads/` ([city-map-editor.md](../src/roads/docs/city-map-editor.md)).
- **Voice Lines**: `src/voice/`, which gives voice actors their bark sheets and reports which barks are in the game
  ([voice-lines.md](../src/voice/docs/voice-lines.md)).

---

### Project structure (MANDATORY)
Each layer is its own project, so a dependency that breaks a rule below is a build error, not a review comment:

```
InteractiveFiction                         the game: the only assembly Godot loads
├── InteractiveFiction.Domain              pure: src/<feature>/models/
│   └── BlipsAndBlops                pure: addons/blipsblops/*/models/
├── BlipsAndBlops.Godot              check: the rest of addons/blipsblops/
│   └── BlipsAndBlops
└── BlipsAndBlops.ArtPipeline        check: addons/blipsblops_art_pipeline/
```

| Project | Location | May use |
| --- | --- | --- |
| `BlipsAndBlops` | `addons/blipsblops/BlipsAndBlops.csproj` | .NET only |
| `BlipsAndBlops.Godot` | `addons/blipsblops/BlipsAndBlops.Godot.csproj` | Godot, `BlipsAndBlops` |
| `BlipsAndBlops.ArtPipeline` | `addons/blipsblops_art_pipeline/BlipsAndBlops.ArtPipeline.csproj` | Godot (incl. editor) |
| `InteractiveFiction.Domain` | `InteractiveFiction.Domain.csproj` | .NET, `BlipsAndBlops` |
| `InteractiveFiction` | `InteractiveFiction.csproj` | everything |

Only the game sees everything. blipsblops never references the game, the domain never references Godot, and
the art pipeline references neither the game nor the rest of blipsblops.

**Pure projects** (`BlipsAndBlops`, `InteractiveFiction.Domain`) are real assemblies. The game and the tests use
them as such, and each has an `AssemblyBoundaryTests` that fails if it gains a Godot or game reference.

**Check projects** (`BlipsAndBlops.Godot`, `BlipsAndBlops.ArtPipeline`) exist because Godot 4.7 registers C#
scripts only from the game assembly: a node or `EditorPlugin` in a referenced assembly cannot be attached to a
scene or enabled. So their sources compile into `InteractiveFiction`, and the check project compiles the same files
against only what that layer may use. The game references them with `ReferenceOutputAssembly="false"`, so every
game build, including the editor's Build, runs the checks, and their output is never loaded.

Rules:
- A new pure file goes under a `models/` folder; a file outside `models/` is on the Godot side.
- Never add a Godot package or a reference to the game or `BlipsAndBlops.Godot` to a pure project, and never
  reference the game from a check project. The fix for a failing boundary is to move the code, not the reference.
- Scripts keep their `.uid` sidecar when they move, so scenes keep resolving them.
- Every library keeps its `bin/` and `obj/` under `.godot/mono/temp/<project>/` (`Directory.Build.props`), since
  `InteractiveFiction` compiles every `.cs` file in the project folder.
- Tests follow the same tree: each test project references the one assembly it tests (see
  [tests/README.md](../tests/README.md)).

---

#### Scene hookup instructions (designer, in the `.tscn` — Claude must not edit scenes)
When a change needs new wiring in an existing scene, write the steps out for the designer. For example, to add
a health bar to a `scenes/hud.tscn`:
1. Under the `Hud` root, add a child `ProgressBar` named `HealthBar`.
2. Add a child `Node` named `HealthPresenter`, and attach `HealthPresenterNode.cs`. It is a consumer, so the bus wires it automatically.
3. Connect `HealthPresenter.HealthChanged(float value)` → `HealthBar.set_value`.

---

### Workflow (STRICT)

Before coding:
1. Analyze the problem
2. Make a plan:
    - Systems involved
    - Data flow
    - Responsibilities
3. Implement the plan

---

## Default Behavior

If unclear:
- Prefer simulation over convenience
- Prefer systems over hacks
- Prefer signals over direct references
- FindChild is not allowed. Use signals to push data down to where it's needed.
- Prefer planning over immediate coding
