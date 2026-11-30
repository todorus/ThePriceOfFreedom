using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Menu.Events;

/// <summary>The player paused the game: the pause menu is shown and the scene is stopped.</summary>
public sealed record GamePausedEvent : IDomainEvent;
