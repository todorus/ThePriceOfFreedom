using BlipsAndBlops.EventBus.Model;
using Godot;

namespace InteractiveFiction.Music.Events;

/// <summary>
/// Asks the music player to play <paramref name="Stream"/> on <paramref name="Channel"/>, crossfading from what plays
/// there. The clip playing, asked for again, plays on. The player answers every change with a
/// <see cref="MusicChangedEvent"/>.
/// </summary>
/// <param name="Channel">The channel, such as <c>background</c> or <c>location</c>; made the first time it is named.</param>
/// <param name="Clip">The clip's id, which tells whether it already plays, such as <c>menu</c> or <c>garage</c>.</param>
/// <param name="Stream">The music.</param>
/// <param name="PausesWithGame">Whether the clip pauses while the game is paused, as a drive's music does.</param>
public sealed record MusicPlayRequestedEvent(string Channel, string Clip, AudioStream Stream, bool PausesWithGame = false)
    : IDomainEvent;
