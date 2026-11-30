using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>Answers a <see cref="StoryLoadedEvent"/>: the integration <paramref name="Integration"/> bound its functions.</summary>
public sealed record StoryIntegrationRegisteredEvent(string StoryId, string Integration) : IDomainEvent;
