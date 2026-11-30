using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Credits.Events;

/// <summary>The player pressed The End, and the credits are fading in.</summary>
public sealed record CreditsShownEvent : IDomainEvent;
