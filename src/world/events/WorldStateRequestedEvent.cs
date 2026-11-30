using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Events;

/// <summary>
/// Asks the world state's owner for the latest world. It answers with a <see cref="WorldStateChangedEvent"/>, so a
/// consumer that joins after the world was first published, such as one in a newly loaded scene, catches up.
/// </summary>
public sealed record WorldStateRequestedEvent : IDomainEvent;
