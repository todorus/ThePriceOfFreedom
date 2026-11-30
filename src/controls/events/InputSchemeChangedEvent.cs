using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Controls.Models;

namespace InteractiveFiction.Controls.Events;

/// <summary>
/// The input scheme the player uses now. The input scheme detector publishes it when the player switches scheme, and
/// in answer to every <see cref="InputSchemeRequestedEvent"/>. It is <see cref="InputScheme.Unknown"/> until the player
/// has given any input; a display does nothing on that and waits for a real scheme.
/// </summary>
public sealed record InputSchemeChangedEvent(InputScheme Scheme) : IDomainEvent;
