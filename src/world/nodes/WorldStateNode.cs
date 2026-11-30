#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.World.Authoring;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.World.Nodes;

/// <summary>
/// Owns the world state at runtime: the latest <see cref="GameWorld"/> and its revision. It lives in the main
/// scene, so the world outlives every scene switch. Once the bus is set up it builds the world from
/// <see cref="World"/> and publishes it as revision 0. It answers every <see cref="WorldStateRequestedEvent"/> with
/// the latest state, and every <see cref="WorldChangeRequestedEvent"/> with the state after merging that change,
/// or with a <see cref="WorldChangeRejectedEvent"/> if the change cannot be applied. A
/// <see cref="WorldResetRequestedEvent"/> builds the world afresh from <see cref="World"/>, as the next revision.
/// </summary>
public partial class WorldStateNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The world the game starts with. Without one the world holds every type but no instances.</summary>
    [Export] public GameWorldResource? World { get; set; }

    private WorldLedger? _ledger;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup()
    {
        if (World is null)
            GD.PushWarning($"{nameof(WorldStateNode)} '{Name}' has no {nameof(World)}; the game world starts empty.");

        _ledger = new WorldLedger(Build());
        PublishState(null);
    }

    private GameWorld Build() => (World ?? new GameWorldResource()).ToGameWorld();

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case WorldStateRequestedEvent:
                PublishState(null);
                break;
            case WorldChangeRequestedEvent change:
                Apply(change);
                break;
            case WorldResetRequestedEvent reset:
                Reset(reset);
                break;
        }
    }

    private void Apply(WorldChangeRequestedEvent change)
    {
        if (_ledger is null)
        {
            Reject(change, "The world is not built yet.");
            return;
        }

        WorldCommit commit;
        try
        {
            commit = _ledger.Apply(change.Changes, change.BasedOnRevision, change.TimeAdvance);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            Reject(change, exception.Message);
            return;
        }

        _ledger = commit.Ledger;
        if (!commit.Conflicts.IsEmpty)
        {
            GD.PushWarning($"{nameof(WorldStateNode)}: change '{change.RequestId}' overwrote {string.Join(", ", commit.Conflicts)}, changed after revision {change.BasedOnRevision}.");
            Publish(new WorldChangeConflictEvent(
                change.RequestId,
                change.BasedOnRevision,
                commit.Conflicts.Select(conflict => conflict.ToString()).ToImmutableList()));
        }

        PublishState(change.RequestId);
    }

    /// <summary>Starts the world afresh, as <see cref="World"/> builds it, as the next revision.</summary>
    private void Reset(WorldResetRequestedEvent reset)
    {
        if (_ledger is null)
        {
            GD.PushError($"{nameof(WorldStateNode)} rejected reset '{reset.RequestId}': the world is not built yet.");
            Publish(new WorldChangeRejectedEvent(reset.RequestId, "The world is not built yet."));
            return;
        }

        _ledger = _ledger.Reset(Build());
        PublishState(reset.RequestId);
    }

    private void Reject(WorldChangeRequestedEvent change, string reason)
    {
        GD.PushError($"{nameof(WorldStateNode)} rejected change '{change.RequestId}': {reason}");
        Publish(new WorldChangeRejectedEvent(change.RequestId, reason));
    }

    private void PublishState(string? requestId)
    {
        if (_ledger is not null)
            Publish(new WorldStateChangedEvent(_ledger.World, _ledger.Revision, requestId));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
