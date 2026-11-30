using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// Asks the save game's owner to go on from the save game: the world as it was saved, and the story handed to the story
/// service. Answered with exactly one <see cref="SaveGameContinuedEvent"/>, once the next story node will go on from it,
/// or <see cref="SaveGameFailedEvent"/>.
/// </summary>
public sealed record SaveGameContinueRequestedEvent(string RequestId) : IDomainEvent;
