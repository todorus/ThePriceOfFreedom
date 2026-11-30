using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Credits.Events;

/// <summary>A person's page of the credits has come into place, and their audio starts.</summary>
/// <param name="Position">Their place in the credits, counting from 1.</param>
/// <param name="Name">Who they are.</param>
public sealed record CreditShownEvent(int Position, string Name) : IDomainEvent;
