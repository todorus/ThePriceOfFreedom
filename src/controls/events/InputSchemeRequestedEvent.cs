using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Controls.Events;

/// <summary>
/// Asks the input scheme detector for the scheme it recorded last. It answers with an
/// <see cref="InputSchemeChangedEvent"/>, so a display that joins after the player last switched, such as one in a
/// newly loaded scene, catches up. The answer is the latest state, so a late or repeated answer is harmless.
/// </summary>
public sealed record InputSchemeRequestedEvent : IDomainEvent;
