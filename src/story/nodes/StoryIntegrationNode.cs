#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Nodes;

/// <summary>
/// Lets stories use one feature: on every <see cref="StoryLoadedEvent"/> it binds the feature's
/// <see cref="IStoryIntegration"/> to the story and answers with a <see cref="StoryIntegrationRegisteredEvent"/>.
/// Each feature that stories can read or change derives a node from this in its own <c>nodes/</c> folder. Put
/// one beside every <c>StoryNode</c> whose stories call that feature's functions.
/// </summary>
public abstract partial class StoryIntegrationNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>A new integration of the feature, for one story.</summary>
    protected abstract IStoryIntegration CreateIntegration();

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is not StoryLoadedEvent loaded)
            return;

        var integration = CreateIntegration();
        try
        {
            integration.Register(loaded.Runtime);
        }
        catch (InvalidOperationException exception)
        {
            // Another node already bound this feature to the story; its functions are there, so still answer.
            GD.PushWarning($"{GetType().Name} '{Name}' could not bind '{integration.Name}' to '{loaded.StoryId}': {exception.Message}");
        }

        EmitDomainEvent?.Invoke(new DomainEventDto
        {
            Value = new StoryIntegrationRegisteredEvent(loaded.StoryId, integration.Name),
        });
    }
}
