using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>Asks the save game's owner whether there is a save game; answered with a <see cref="SaveGameStatusEvent"/>.</summary>
public sealed record SaveGameStatusRequestedEvent : IDomainEvent;
