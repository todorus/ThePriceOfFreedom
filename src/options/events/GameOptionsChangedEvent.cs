using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Options.Events;

/// <summary>
/// The options the game plays with now, within their bounds. The <c>GameOptions</c> autoload publishes it once the
/// bus is set up, in answer to every <see cref="GameOptionsRequestedEvent"/>, and as the one answer to a
/// <see cref="GameOptionsChangeRequestedEvent"/> it applied, carrying that request's id.
/// </summary>
/// <param name="Options">The options.</param>
/// <param name="RequestId">The change request this answers; <c>null</c> when it answers none.</param>
public sealed record GameOptionsChangedEvent(GameOptions Options, string? RequestId = null) : IDomainEvent;
