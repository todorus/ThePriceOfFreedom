using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Credits.Events;

/// <summary>The credits are over and have faded out; <paramref name="Skipped"/> tells whether the player cut the roll short.</summary>
public sealed record CreditsEndedEvent(bool Skipped) : IDomainEvent;
