using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// Whether there is a save game to continue. Published by the save game's owner once the bus is set up, in answer to
/// every <see cref="SaveGameStatusRequestedEvent"/>, and whenever a save is written or deleted.
/// </summary>
public sealed record SaveGameStatusEvent(bool Exists) : IDomainEvent;
