using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// The save game is loaded: the world is as it was saved, and the story service holds the story. The requester may now
/// go to the scene that plays <paramref name="StoryId"/>.
/// </summary>
public sealed record SaveGameContinuedEvent(string RequestId, string StoryId) : IDomainEvent;
