#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Events;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Missions.Nodes;

/// <summary>
/// Completes the mission once its drive is over (<see cref="DriveFinishedEvent"/>): it moves the player to the
/// mission's destination, then tells the story how the mission went. It sits in the driving scene, as that is where
/// the drive ends.
/// </summary>
/// <remarks>
/// The destination is the one of the <see cref="DriveRequestedEvent"/> the scene started from. The node asks the
/// world's owner to move the player character there (<see cref="WorldChangeRequestedEvent"/>), and only once the owner
/// has answered that request (<see cref="WorldStateChangedEvent"/> with its id, or a
/// <see cref="WorldChangeRejectedEvent"/>, which is logged as an error) does it set the mission's outcome
/// (<see cref="MissionOutcome"/>) on the suspended story with a <see cref="StoryVariablesSetRequestedEvent"/>. The story
/// service holds the story back until it has the outcome, so the story never goes on before the player has arrived.
/// <para>
/// A drive without a destination, such as the start menu's test drive, moves no one, and has no story waiting either:
/// the service rejects the values, and this node only notes it. It is a bus participant, so it needs no connections.
/// </para>
/// </remarks>
[GlobalClass]
public partial class MissionOutcomeNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private GameWorld? _world;
    private long _revision = -1;
    private LocationId? _destination;

    // The outcome waiting for the player to be moved, and the request it waits on.
    private DriveFinishedEvent? _finished;
    private string? _moveRequest;

    private string? _request;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() => Publish(new WorldStateRequestedEvent());

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case DriveRequestedEvent requested:
                _destination = requested.Destination;
                break;
            case WorldStateChangedEvent state:
                // Several answers can cross; only a newer world replaces the one held.
                if (state.Revision >= _revision)
                {
                    _world = state.World;
                    _revision = state.Revision;
                }
                if (_moveRequest is not null && state.RequestId == _moveRequest)
                    TellTheStory();
                break;
            case WorldChangeRejectedEvent rejected when _moveRequest is not null && rejected.RequestId == _moveRequest:
                GD.PushError(
                    $"{nameof(MissionOutcomeNode)} '{Name}' could not move the player to '{_destination}': " +
                    $"{rejected.Reason}. The story goes on without the move.");
                TellTheStory();
                break;
            case DriveFinishedEvent finished:
                Complete(finished);
                break;
            case StoryVariablesSetEvent set when set.RequestId == _request:
                _request = null;
                break;
            case StoryVariablesSetRejectedEvent rejected when rejected.RequestId == _request:
                _request = null;
                GD.Print($"{nameof(MissionOutcomeNode)} '{Name}': no mission's story took the outcome: {rejected.Reason}");
                break;
        }
    }

    private void Complete(DriveFinishedEvent finished)
    {
        _finished = finished;
        if (Moved() is not { } player)
        {
            TellTheStory();
            return;
        }

        // Waiting before asking: the world's owner may answer before Publish returns.
        _moveRequest = Guid.NewGuid().ToString();
        Publish(new WorldChangeRequestedEvent(
            _moveRequest, _revision, [player], 0, [$"mission: player to {_destination}"]));
    }

    /// <summary>The player character moved to the destination; <c>null</c> when there is none, or no one to move.</summary>
    private Character? Moved()
    {
        if (_destination is not { } destination)
            return null;
        if (_world is not { } world)
        {
            GD.PushError(
                $"{nameof(MissionOutcomeNode)} '{Name}' does not know the world, so it cannot move the player to " +
                $"'{destination}'. Run the main scene.");
            return null;
        }

        try
        {
            return world.MovePlayer(destination);
        }
        catch (Exception exception) when (exception is UnknownWorldIdException or UnsupportedWorldTypeException)
        {
            GD.PushError($"{nameof(MissionOutcomeNode)} '{Name}' cannot move the player to '{destination}': {exception.Message}");
            return null;
        }
    }

    private void TellTheStory()
    {
        if (_finished is not { } finished)
            return;

        _finished = null;
        _moveRequest = null;
        // Waiting before asking: the service may answer before Publish returns.
        _request = Guid.NewGuid().ToString();
        Publish(new StoryVariablesSetRequestedEvent(_request, MissionOutcome.Variables(finished.DeadlineMet)));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
