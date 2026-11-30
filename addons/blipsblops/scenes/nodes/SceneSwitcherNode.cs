#nullable enable
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using BlipsAndBlops.Util;
using Godot;
using System;

namespace BlipsAndBlops.Scenes.Nodes;

/// <summary>
/// Holds the current subscene of the main scene as its only child. On a
/// <see cref="SceneChangeRequestedEvent"/> it asks the event bus to unregister the current subscene through
/// <see cref="SceneUnloading"/> and frees it once the bus answers. Once the old root has left the tree, it instantiates
/// the requested scene in its place, so two subscenes never share the tree, not even for a frame, hands the new root to
/// the bus through <see cref="SceneLoaded"/>, and once the bus answers that the root is
/// registered, logs <c>SceneSwitcherNode: '&lt;path&gt;' is running.</c> and publishes <see cref="SceneChangedEvent"/>
/// followed by the request's <see cref="SceneChangeRequestedEvent.Argument"/>, if any. Subscenes carry no event bus
/// of their own.
/// </summary>
public partial class SceneSwitcherNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>Raised with each subscene root once it is in the tree; connect to <c>EventBusNode.Register</c>.</summary>
    [Signal] public delegate void SceneLoadedEventHandler(Node root);

    /// <summary>Raised with the current subscene root before it is freed; connect to <c>EventBusNode.Unregister</c>.</summary>
    [Signal] public delegate void SceneUnloadingEventHandler(Node root);

    [Export] public PackedScene? StartScene { get; set; }

    private Node? _current;

    // The switch in progress: the scene coming in, and the root the bus is unregistering or registering for it.
    private PackedScene? _incoming;
    private IDomainEvent? _argument;
    private Node? _unloading;
    private Node? _loading;

    // A request made while a switch was in progress, started once that switch is done. Only the latest is kept.
    private SceneChangeRequestedEvent? _queued;

    public event Action<DomainEventDto>? EmitDomainEvent;

    private bool Switching => _incoming is not null;

    public override void _Ready()
    {
        if (StartScene is not null)
            Begin(StartScene);
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is not SceneChangeRequestedEvent requested)
            return;

        if (Switching)
        {
            if (_queued is not null)
                GD.PushWarning($"{nameof(SceneSwitcherNode)} dropped the queued request for '{_queued.ScenePath}' in favour of '{requested.ScenePath}'.");
            _queued = requested;
            return;
        }

        Start(requested);
    }

    private void Start(SceneChangeRequestedEvent requested)
    {
        // A scene loaded again, such as the next drive, can otherwise get back a cached resource whose C# wrapper was
        // collected but not yet finalized; a debug build then stops on the finalizer thread (see Finalizers).
        Finalizers.Drain();
        PackedScene? scene = ResourceLoader.Load<PackedScene>(requested.ScenePath);
        if (scene is null)
        {
            GD.PushError($"{nameof(SceneSwitcherNode)} could not load scene '{requested.ScenePath}'; keeping the current scene.");
            return;
        }

        // Deferred so the tree is never changed in the middle of the bus fanning out an event.
        _incoming = scene;
        _argument = requested.Argument;
        CallDeferred(MethodName.Unload);
    }

    /// <summary>Answer to <see cref="SceneUnloading"/>; connect from <c>EventBusNode.Unregistered</c>.</summary>
    public void OnSceneUnregistered(Node root)
    {
        if (_unloading is null || root != _unloading)
            return;

        _unloading = null;
        _current = null;
        // The root is freed at the end of the frame. The next scene comes in only once it has gone: a scene and its
        // successor, such as a drive restarted from within itself, must never share the tree, since some engine
        // resources do not survive two of the same scene at once (two driving scenes overlapping for a frame froze the
        // engine a few seconds later).
        root.Connect(Node.SignalName.TreeExited, Callable.From(OnUnloadedExited), (uint)ConnectFlags.OneShot);
        root.QueueFree();
    }

    private void OnUnloadedExited()
    {
        // The switcher itself leaving the tree, as the game quits, takes its subscene with it: nothing comes in then.
        if (!IsInsideTree() || IsQueuedForDeletion())
            return;
        CallDeferred(MethodName.Load);
    }

    /// <summary>Answer to <see cref="SceneLoaded"/>; connect from <c>EventBusNode.Registered</c>.</summary>
    public void OnSceneRegistered(Node root)
    {
        if (_loading is null || root != _loading || _incoming is not { } scene)
            return;

        IDomainEvent? argument = _argument;
        _loading = null;
        _incoming = null;
        _argument = null;
        // Also in release builds, which keep no telemetry: the export smoke test looks for the start scene's line.
        GD.Print($"{nameof(SceneSwitcherNode)}: '{scene.ResourcePath}' is running.");
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new SceneChangedEvent(scene.ResourcePath) });

        // The scene's participants have run OnBusSetup, so none of them can reset what the argument starts.
        if (argument is not null)
            EmitDomainEvent?.Invoke(new DomainEventDto { Value = argument });

        if (_queued is { } next && !Switching)
        {
            _queued = null;
            Start(next);
        }
    }

    private void Begin(PackedScene scene)
    {
        _incoming = scene;
        Unload();
    }

    private void Unload()
    {
        if (_current is null)
        {
            Load();
            return;
        }

        // Waiting before asking: the bus may answer before EmitSignal returns.
        _unloading = _current;
        EmitSignalSceneUnloading(_current);
    }

    private void Load()
    {
        Node root = _incoming!.Instantiate();
        AddChild(root);
        _current = root;

        _loading = root;
        EmitSignalSceneLoaded(root);
    }
}
