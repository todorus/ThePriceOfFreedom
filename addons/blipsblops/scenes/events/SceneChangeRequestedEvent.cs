#nullable enable
using BlipsAndBlops.EventBus.Model;

namespace BlipsAndBlops.Scenes.Events;

/// <summary>
/// Asks the main scene's switcher to replace the current subscene with the scene at
/// <paramref name="ScenePath"/> (a <c>res://</c> path, so telemetry records which scene).
/// <paramref name="Argument"/>, when set, is what the new scene starts from: the switcher publishes it once the
/// scene is wired to the bus and set up, right after <see cref="SceneChangedEvent"/>.
/// </summary>
public sealed record SceneChangeRequestedEvent(string ScenePath, IDomainEvent? Argument = null) : IDomainEvent;
