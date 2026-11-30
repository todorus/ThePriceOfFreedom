# Scene switching

The game runs from one persistent main scene, `scenes/main.tscn`. It owns the only event bus and
holds the current subscene, such as the start menu (`scenes/start_menu.tscn`) or the hello world
scene (`scenes/hello_world.tscn`). Subscenes carry no `EventBusNode` of their own. The main scene plumbs
them into its bus as they are loaded, so one telemetry session spans every scene the player visits.

The code lives in `addons/blipsblops/scenes/`.

## Flow

```
SceneChangeButtonNode pressed
  └─ publishes SceneChangeRequestedEvent(ScenePath, Argument)
       → EventBusNode → SceneSwitcherNode.OnDomainEvent
            └─ deferred: SceneUnloading(current root) → EventBusNode.Unregister
                 └─ Unregistered(root) → SceneSwitcherNode.OnSceneUnregistered
                      └─ frees the current subscene
                      └─ deferred, once it has left the tree: instantiates ScenePath as its child
                      └─ SceneLoaded(new root) → EventBusNode.Register
                           └─ deferred: OnBusSetup on the new participants
                           └─ Registered(new root) → SceneSwitcherNode.OnSceneRegistered
                                └─ publishes SceneChangedEvent(ScenePath)
                                └─ publishes Argument, if the request carried one
```

- **`SceneChangeRequestedEvent(string ScenePath, IDomainEvent? Argument = null)`**: any publisher may
  request a switch. It carries the `res://` path rather than the `PackedScene`, so telemetry records
  which scene was asked for.
- **The argument** is what the new scene starts from, such as the level a menu asks a game scene to
  load. It is any domain event, and the switcher publishes it as it is, right after
  `SceneChangedEvent`. By then the new scene is wired and its participants have run `OnBusSetup`, so
  its consumers receive it and none of them can reset what it starts. The request's telemetry records
  the argument, and the argument is recorded again when it is published.
- **`SceneChangedEvent(string ScenePath)`**: the new subscene is in the tree, wired to the bus, and its
  participants have run `OnBusSetup`. Its consumers receive this event too.
- **`SceneSwitcherNode`** starts a switch on the next idle frame (`CallDeferred`), so the tree never
  changes while the bus is still fanning out the request. A path that does not load is reported with
  `GD.PushError`, and the current scene stays. A request that arrives while a switch is still in
  progress waits and starts once that switch is done. This covers a scene that asks for the next one
  while it is being set up. Only the latest waiting request is kept, and replacing one is logged with a
  warning. Its **Start Scene** is loaded the same way in `_Ready`.
- **The switcher waits for the bus.** Unregistering and registering are requests with a result, and
  the root node is the correlation id. The switcher records which root it is waiting for before it
  emits `SceneUnloading` or `SceneLoaded`, and ignores a result for any other root. It frees the
  outgoing scene only once the bus has answered `Unregistered`, and announces the new scene only once
  the bus has answered `Registered`. Both stay correct when the connections are deferred.
- **One subscene at a time.** The switcher instantiates the incoming scene only once the outgoing root
  has left the tree (its `TreeExited`, at the end of the frame it is freed in), on the next idle frame.
  So the two never share the tree, not even for a frame, which leaves one frame without a subscene.
  This matters when a scene asks for itself again, such as a drive restarted after a failure: two
  driving scenes in the tree at once froze the engine a few seconds later.
- **Finalizers run before each load.** The switcher calls `Finalizers.Drain()`
  (`addons/blipsblops/util/Finalizers.cs`) right before it loads the requested scene. A scene loaded
  again, such as the next drive, could otherwise get back a cached resource with a C# script whose
  wrapper the GC had collected but not yet finalized. Godot cannot get that wrapper back, and in a
  debug build (the editor, headless verifications) the finalizer then stops the engine at
  `CRASH_COND(gchandle.is_released())`, exit code 134. It costs two full garbage collections per scene
  change.
- **`EventBusNode.Register(Node root)`** wires every `IDomainEventConsumer` and
  `IDomainEventPublisher` in that subtree, then calls `OnBusSetup` (deferred) on the participants it
  just found, and answers with `Registered(root)`. It skips nodes that are already wired, so the bus's
  own walk of the tree on `_Ready` and a `Register` for the same subtree never subscribe a node twice.
- **`EventBusNode.Unregister(Node root)`** unsubscribes every consumer and publisher in that subtree
  and drops any `OnBusSetup` still pending for them, then answers with `Unregistered(root)`. The
  outgoing scene receives no event after that, so its nodes never handle one while they are freed.
- **`SceneChangeButtonNode`** is a `Button` that publishes a request for its **Scene** when pressed.

## Scene wiring

`scenes/main.tscn` and `scenes/start_menu.tscn` carry this wiring already. It is listed here so it
can be recreated or moved.

### `scenes/main.tscn` (the project's main scene)

| Node | Script | Settings |
| --- | --- | --- |
| `Main` (`Node`) | | |
| `EventBus` | `EventBusNode.cs` | Keep it the first child, so it is ready, and has wired the switcher, before the start scene publishes `SceneChangedEvent`. |
| `SceneSwitcher` | `SceneSwitcherNode.cs` | **Start Scene** `scenes/start_menu.tscn`. |

Connections:

| Signal | Target method |
| --- | --- |
| `SceneSwitcher.SceneLoaded` | `EventBus.Register` |
| `SceneSwitcher.SceneUnloading` | `EventBus.Unregister` |
| `EventBus.Registered` | `SceneSwitcher.OnSceneRegistered` |
| `EventBus.Unregistered` | `SceneSwitcher.OnSceneUnregistered` |

### `scenes/start_menu.tscn`

| Node | Script | Settings |
| --- | --- | --- |
| `StartMenu` (`Control`, full rect) | | |
| `Center` (`CenterContainer`, full rect) | | |
| `Center/Start` (`Button`) | `SceneChangeButtonNode.cs` | **Text** "Start", **Scene** `scenes/hello_world.tscn`. |
| `DevTools/Driving` (`Button`) | `src/driving/nodes/DriveButtonNode.cs` | **Text** "Driving", **Scene** `scenes/driving/driving.tscn`, **Distance** 3000: its request carries a `DriveRequestedEvent` as the argument the driving scene starts from. |

No bus connections are needed: the bus discovers the button when the menu is registered.

### `scenes/hello_world.tscn`

| Node | Script | Settings |
| --- | --- | --- |
| `HelloWorld` (`Control`, full rect) | | |
| `Center` (`CenterContainer`, full rect) | | |
| `Center/Label` (`Label`) | | **Text** "Hello, World!". |

### Adding another switchable scene
1. Build the scene without an `EventBusNode`.
2. Add a `SceneChangeButtonNode` wherever the player should be able to reach it, and set its **Scene**.
   Any other node can request the switch by publishing a `SceneChangeRequestedEvent` itself.
3. If the scene needs data to start from, have the requesting node pass it as the request's
   **Argument**, and handle that event in the scene's consumers.

## Limitations
- **A subscene played on its own (F6) has no bus.** Run the project's main scene instead.
