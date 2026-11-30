using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// Asks the save game's owner to start a new game: the save game is deleted, the world starts afresh and no story is
/// held suspended. Answered with exactly one <see cref="SaveGameNewStartedEvent"/> or <see cref="SaveGameFailedEvent"/>.
/// </summary>
public sealed record SaveGameNewRequestedEvent(string RequestId) : IDomainEvent;
