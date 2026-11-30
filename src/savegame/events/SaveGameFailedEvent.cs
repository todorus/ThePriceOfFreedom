using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>
/// The continue, new game or clear with this <paramref name="RequestId"/> could not be done, for
/// <paramref name="Reason"/>, which can be shown to the player.
/// </summary>
public sealed record SaveGameFailedEvent(string RequestId, string Reason) : IDomainEvent;
