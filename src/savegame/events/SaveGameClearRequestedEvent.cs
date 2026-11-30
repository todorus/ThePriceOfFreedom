using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// Asks the save game's owner to delete the save game, and nothing else (a debug tool). Answered with exactly one
/// <see cref="SaveGameClearedEvent"/> or <see cref="SaveGameFailedEvent"/>.
/// </summary>
public sealed record SaveGameClearRequestedEvent(string RequestId) : IDomainEvent;
