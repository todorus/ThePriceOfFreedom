#nullable enable
using System;
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using Godot;
using DomainEventDto = BlipsAndBlops.EventBus.Model.DomainEventDto;

namespace BlipsAndBlops.EventBus.Nodes;

public partial class EventBusNode : Node, IEventBus
{
    [Signal] public delegate void DomainEventEventHandler(DomainEventDto dto);

    /// <summary>
    /// Answers <see cref="Register"/> for <paramref name="root"/>: its subtree is wired and every participant in it
    /// has run <see cref="IBusParticipant.OnBusSetup"/>.
    /// </summary>
    [Signal] public delegate void RegisteredEventHandler(Node root);

    /// <summary>Answers <see cref="Unregister"/> for <paramref name="root"/>: nothing in its subtree is wired any more.</summary>
    [Signal] public delegate void UnregisteredEventHandler(Node root);

    private TelemetrySystem? _telemetrySystem;

    public event Action<DomainEventDto>? EventPublished;

    // Every node already wired, so registering an overlapping subtree never subscribes twice.
    private readonly HashSet<Node> _registered = new();

    // Participants wired since the last OnBusSetup round, notified once their tree is fully ready.
    private readonly List<IBusParticipant> _pendingSetup = new();

    // Roots registered since the last OnBusSetup round, answered with Registered once it has run.
    private readonly List<Node> _pendingRoots = new();

    public override void _Ready()
    {
        base._Ready();
        Register(GetTree().Root);

        // Telemetry consumers only run in debug builds (editor + debug exports).
        // Release exports skip the whole pipeline so shipped builds pay no
        // per-event serialization cost and write no session CSVs.
        if (OS.HasFeature("debug"))
        {
            _telemetrySystem = new TelemetrySystem(new List<ITelemetryConsumer> { new CsvTelemetryConsumer() });
            _telemetrySystem.Initialize(this);
        }
    }

    /// <summary>
    /// Wires every consumer and publisher in <paramref name="root"/>'s subtree to this bus and
    /// queues their <see cref="IBusParticipant.OnBusSetup"/>, then answers with <see cref="Registered"/>.
    /// Called for the whole tree on <c>_Ready</c>, and by the scene switcher for each subscene it adds.
    /// Nodes that are already wired are skipped, so the order of the two calls does not matter.
    /// </summary>
    public void Register(Node root)
    {
        RegisterTree(root);
        _pendingRoots.Add(root);

        // Notify participants after the bus is fully wired AND every node's _Ready has run.
        // Deferred so this is the single, centralized "everything is set up" handoff, replacing
        // per-publisher CallDeferred guesses about tree-ready order.
        CallDeferred(MethodName.NotifyBusSetup);
    }

    /// <summary>
    /// Unwires every consumer and publisher in <paramref name="root"/>'s subtree, so a scene that is about to be
    /// freed stops receiving and sending events, then answers with <see cref="Unregistered"/>.
    /// </summary>
    public void Unregister(Node root)
    {
        UnregisterTree(root);
        EmitSignalUnregistered(root);
    }

    private void NotifyBusSetup()
    {
        IBusParticipant[] participants = _pendingSetup.ToArray();
        _pendingSetup.Clear();
        foreach (IBusParticipant participant in participants)
            participant.OnBusSetup();

        Node[] roots = _pendingRoots.ToArray();
        _pendingRoots.Clear();
        foreach (Node root in roots)
            if (IsInstanceValid(root))
                EmitSignalRegistered(root);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        _telemetrySystem?.Tick(delta);
    }

    /// <summary>
    /// Walks the subtree and lets every <see cref="IDomainEventConsumer"/> and
    /// <see cref="IDomainEventPublisher"/> wire itself to this bus. Intentionally violates the
    /// "no node searching" rule so NPCs don't have to be connected to the bus by hand in each scene.
    /// </summary>
    private void RegisterTree(Node node)
    {
        if (_registered.Add(node))
        {
            if (node is IDomainEventConsumer consumer)
                EventPublished += consumer.OnDomainEvent;

            if (node is IDomainEventPublisher publisher)
                publisher.EmitDomainEvent += OnDomainEvent;

            if (node is IBusParticipant participant)
                _pendingSetup.Add(participant);
        }

        foreach (var child in node.GetChildren())
            RegisterTree(child);
    }

    private void UnregisterTree(Node node)
    {
        if (_registered.Remove(node))
        {
            if (node is IDomainEventConsumer consumer)
                EventPublished -= consumer.OnDomainEvent;

            if (node is IDomainEventPublisher publisher)
                publisher.EmitDomainEvent -= OnDomainEvent;

            if (node is IBusParticipant participant)
                _pendingSetup.Remove(participant);
        }

        foreach (var child in node.GetChildren())
            UnregisterTree(child);
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        Publish(dto);
    }

    private void Publish(DomainEventDto dto)
    {
        // A presenter is an independent projection of committed state. One broken projection must
        // not prevent the camera, cursor, telemetry, or other presenters from seeing the event.
        if (EventPublished != null)
            foreach (Delegate subscriber in EventPublished.GetInvocationList())
                try
                {
                    ((Action<DomainEventDto>)subscriber)(dto);
                }
                catch (Exception exception)
                {
                    GD.PushError($"{nameof(EventBusNode)} consumer '{subscriber.Method.DeclaringType?.Name}.{subscriber.Method.Name}' failed while handling '{dto.Value?.GetType().Name}': {exception}");
                }
        EmitSignalDomainEvent(dto);
    }

    private void Publish(IDomainEvent evt) =>
        Publish(new DomainEventDto { Value = evt });
}
