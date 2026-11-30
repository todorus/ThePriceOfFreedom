using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Events;

/// <summary>
/// The world state's owner could not apply a <see cref="WorldChangeRequestedEvent"/>, for example because it was
/// based on a revision that does not exist or changes a type the world does not hold. The world is unchanged. This
/// is the request's only answer: no <see cref="WorldStateChangedEvent"/> follows for it.
/// </summary>
public sealed record WorldChangeRejectedEvent(string RequestId, string Reason) : IDomainEvent;
