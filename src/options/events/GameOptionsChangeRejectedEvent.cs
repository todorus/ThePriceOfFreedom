using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Options.Events;

/// <summary>
/// The <c>GameOptions</c> autoload could not keep the options of a <see cref="GameOptionsChangeRequestedEvent"/>, as
/// the options file could not be written. The options are unchanged. This is the request's only answer.
/// </summary>
public sealed record GameOptionsChangeRejectedEvent(string RequestId, string Reason) : IDomainEvent;
