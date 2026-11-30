using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Locations.Events;

/// <summary>The dialog of the story is the view in use: nothing is offered on the map, and the map ignores the mouse.</summary>
public sealed record MapOptionsWithdrawnEvent(string StoryId) : IDomainEvent;
