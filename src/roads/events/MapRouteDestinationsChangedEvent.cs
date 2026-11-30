using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Roads.Events;

/// <summary>The destinations of the map's current nonempty preview and journey routes.</summary>
public sealed record MapRouteDestinationsChangedEvent(ImmutableList<LocationId> Destinations) : IDomainEvent;
