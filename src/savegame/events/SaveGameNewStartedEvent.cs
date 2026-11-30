using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>A new game is set up; the requester may now go to the scene that plays the story.</summary>
public sealed record SaveGameNewStartedEvent(string RequestId) : IDomainEvent;
