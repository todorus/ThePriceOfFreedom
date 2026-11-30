using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Events;

/// <summary>
/// A change replaced instances that someone else had changed after the revision it was based on. Nothing is
/// locked, so the change was applied anyway and the other change to these instances is lost. Published right
/// before the <see cref="WorldStateChangedEvent"/> that answers the request, so telemetry shows which writes
/// collided.
/// </summary>
/// <param name="RequestId">The request whose change won.</param>
/// <param name="BasedOnRevision">The revision that request was based on.</param>
/// <param name="Entities">The instances that were overwritten, as type and id.</param>
public sealed record WorldChangeConflictEvent(string RequestId, long BasedOnRevision, ImmutableList<string> Entities)
    : IDomainEvent;
