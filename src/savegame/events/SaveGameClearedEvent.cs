using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>There is no save game any more.</summary>
public sealed record SaveGameClearedEvent(string RequestId) : IDomainEvent;
