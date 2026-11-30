using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Menu.Events;

/// <summary>The player resumed the game: the pause menu is hidden and the scene runs again.</summary>
public sealed record GameResumedEvent : IDomainEvent;
