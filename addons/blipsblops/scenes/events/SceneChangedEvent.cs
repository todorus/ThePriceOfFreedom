using BlipsAndBlops.EventBus.Model;

namespace BlipsAndBlops.Scenes.Events;

/// <summary>
/// The scene at <paramref name="ScenePath"/> is now the current subscene: it is in the tree and
/// wired to the event bus.
/// </summary>
public sealed record SceneChangedEvent(string ScenePath) : IDomainEvent;
