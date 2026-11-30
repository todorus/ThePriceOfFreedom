using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Events;

/// <summary>
/// Asks the world state's owner to start the world afresh, as the designer authored it, such as for a new game or
/// before a save game is loaded onto it. It answers with exactly one <see cref="WorldStateChangedEvent"/> carrying the
/// same <paramref name="RequestId"/>, with a revision above every earlier one, or with a
/// <see cref="WorldChangeRejectedEvent"/> if the world is not built yet.
/// </summary>
/// <param name="RequestId">A stable id the requester recognises the answer by.</param>
public sealed record WorldResetRequestedEvent(string RequestId) : IDomainEvent;
