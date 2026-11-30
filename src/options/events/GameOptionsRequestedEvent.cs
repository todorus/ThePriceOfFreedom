using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Options.Events;

/// <summary>
/// Asks the options' owner, the <c>GameOptions</c> autoload, for the options. It answers with a
/// <see cref="GameOptionsChangedEvent"/>, so a consumer in a newly loaded scene catches up.
/// </summary>
public sealed record GameOptionsRequestedEvent : IDomainEvent;
