#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Conversations.Events;
using InteractiveFiction.Story.Events;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Conversations.Nodes;

/// <summary>
/// Takes the player to the conversation they picked on the map (<see cref="ConversationChosenEvent"/>), then makes the
/// story's choice, so the story goes on with the player there.
/// </summary>
/// <remarks>
/// It asks the world's owner to move the player character (<see cref="WorldChangeRequestedEvent"/>) and makes the
/// choice (<see cref="StoryChoiceSelectedEvent"/>) only once the owner has answered that request: with the
/// <see cref="WorldStateChangedEvent"/> carrying its id, or with a <see cref="WorldChangeRejectedEvent"/>, which is
/// logged as an error. Either way the story goes on, as a story that cannot go on would leave the player stuck. A
/// world that names no player character has no one to move, and the choice is made at once. It takes one conversation
/// at a time, and ignores another picked while one waits. It is a bus participant, so it needs no connections.
/// </remarks>
[GlobalClass]
public partial class ConversationNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private GameWorld? _world;
    private long _revision = -1;

    // The conversation waiting for the player to be moved, and the request it waits on.
    private ConversationChosenEvent? _conversation;
    private string? _request;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() => Publish(new WorldStateRequestedEvent());

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case WorldStateChangedEvent state:
                // Several answers can cross; only a newer world replaces the one held.
                if (state.Revision >= _revision)
                {
                    _world = state.World;
                    _revision = state.Revision;
                }
                if (_request is not null && state.RequestId == _request)
                    GoOn();
                break;
            case WorldChangeRejectedEvent rejected when _request is not null && rejected.RequestId == _request:
                GD.PushError(
                    $"{nameof(ConversationNode)} '{Name}' could not move the player to '{_conversation?.Conversation.Location}': " +
                    $"{rejected.Reason}. The story goes on without the move.");
                GoOn();
                break;
            case ConversationChosenEvent chosen:
                Start(chosen);
                break;
        }
    }

    private void Start(ConversationChosenEvent chosen)
    {
        if (_conversation is { } waiting)
        {
            GD.PushWarning(
                $"{nameof(ConversationNode)} '{Name}' ignored the conversation at '{chosen.Conversation.Location}': the " +
                $"player is still on the way to '{waiting.Conversation.Location}'.");
            return;
        }

        _conversation = chosen;
        if (Moved(chosen) is not { } player)
        {
            GoOn();
            return;
        }

        // Waiting before asking: the world's owner may answer before Publish returns.
        _request = Guid.NewGuid().ToString();
        Publish(new WorldChangeRequestedEvent(
            _request,
            _revision,
            [player],
            0,
            [$"conversation: player to {chosen.Conversation.Location}"]));
    }

    /// <summary>The player character moved to the conversation; <c>null</c> when there is no one to move.</summary>
    private Character? Moved(ConversationChosenEvent chosen)
    {
        if (_world is not { } world)
        {
            GD.PushError(
                $"{nameof(ConversationNode)} '{Name}' does not know the world, so it cannot move the player to " +
                $"'{chosen.Conversation.Location}'. Run the main scene.");
            return null;
        }

        try
        {
            return world.MovePlayer(chosen.Conversation.Location);
        }
        catch (Exception exception) when (exception is UnknownWorldIdException or UnsupportedWorldTypeException)
        {
            GD.PushError(
                $"{nameof(ConversationNode)} '{Name}' cannot move the player to '{chosen.Conversation.Location}': " +
                exception.Message);
            return null;
        }
    }

    private void GoOn()
    {
        if (_conversation is not { } conversation)
            return;

        _conversation = null;
        _request = null;
        Publish(new StoryChoiceSelectedEvent(conversation.StoryId, conversation.Turn, conversation.ChoiceIndex));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
