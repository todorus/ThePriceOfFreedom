using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Picks choice <paramref name="Index"/> of the <see cref="StoryChoicesEvent"/> of <paramref name="Turn"/>, after
/// which the story reads on. A selection for any other turn is ignored.
/// </summary>
public sealed record StoryChoiceSelectedEvent(string StoryId, int Turn, int Index) : IDomainEvent;
