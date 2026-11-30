#nullable enable

using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Music.Events;

/// <summary>
/// The music on <paramref name="Channel"/> changed: <paramref name="Clip"/> fades in and <paramref name="Previous"/>
/// fades out. Published by the music player so telemetry shows what plays and when; nothing needs to answer it.
/// </summary>
/// <param name="Channel">The channel that changed.</param>
/// <param name="Clip">The id of the clip that now plays on it; <c>null</c> after a stop.</param>
/// <param name="Previous">The id of the clip that played on it before; <c>null</c> when none did.</param>
public sealed record MusicChangedEvent(string Channel, string? Clip, string? Previous) : IDomainEvent;
