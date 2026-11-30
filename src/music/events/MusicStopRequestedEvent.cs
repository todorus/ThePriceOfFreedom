using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Music.Events;

/// <summary>Asks the music player to fade out what plays on <paramref name="Channel"/>, if anything.</summary>
public sealed record MusicStopRequestedEvent(string Channel) : IDomainEvent;
