using System.Collections.Immutable;

namespace InteractiveFiction.Music.Models;

/// <summary>
/// What the music player is to do on one channel: fade a clip out, fade one in, both (a crossfade), or nothing.
/// </summary>
/// <param name="Channel">The channel that changes, as the channels know it.</param>
/// <param name="FadeOut">The id of the clip to fade out; <c>null</c> to keep what plays.</param>
/// <param name="FadeIn">The id of the clip to fade in; <c>null</c> to start none.</param>
public sealed record MusicChange(string Channel, string? FadeOut, string? FadeIn)
{
    /// <summary>Whether anything changes.</summary>
    public bool IsNone => FadeOut is null && FadeIn is null;
}

/// <summary>
/// Which clip plays on each music channel. A channel plays one clip at a time, until it is stopped or another clip
/// starts on it: then the two crossfade. Channels play over each other, and each is made the first time it is named.
/// </summary>
/// <param name="Playing">The id of the clip playing on each channel that plays one, by channel.</param>
/// <remarks>
/// <list type="bullet">
/// <item>A clip that is not playing on its channel fades in, and the one that was fades out.</item>
/// <item>The clip playing, asked for again on its channel, changes nothing: it plays on, without starting over.</item>
/// <item><see cref="Stop"/> fades out what plays on the channel.</item>
/// </list>
/// Channels and clips are trimmed. A channel is matched in any capitalisation, a clip exactly.
/// </remarks>
public sealed record MusicChannels(ImmutableDictionary<string, string> Playing)
{
    /// <summary>The channel of the themes that exclude each other: the start menu's, the map's, a drive's, the credits'.</summary>
    public const string Background = "background";

    /// <summary>The channel of the location tracks, which play over the background.</summary>
    public const string Location = "location";

    /// <summary>No channel plays anything.</summary>
    public static readonly MusicChannels Silent =
        new(ImmutableDictionary.Create<string, string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>The id of the clip playing on <paramref name="channel"/>; <c>null</c> when none does.</summary>
    public string? On(string channel) => Playing.GetValueOrDefault(Name(channel, nameof(channel)));

    /// <summary>Plays <paramref name="clip"/> on <paramref name="channel"/>, crossfading from what plays there.</summary>
    /// <returns>The channels afterwards, and what the player is to do.</returns>
    public (MusicChannels Next, MusicChange Change) Play(string channel, string clip)
    {
        var name = Name(channel, nameof(channel));
        var id = Name(clip, nameof(clip));
        var playing = Playing.GetValueOrDefault(name);
        if (playing == id)
            return (this, new MusicChange(name, null, null));
        return (new MusicChannels(Playing.SetItem(name, id)), new MusicChange(name, playing, id));
    }

    /// <summary>Fades out what plays on <paramref name="channel"/>, if anything.</summary>
    /// <returns>The channels afterwards, and what the player is to do.</returns>
    public (MusicChannels Next, MusicChange Change) Stop(string channel)
    {
        var name = Name(channel, nameof(channel));
        return Playing.TryGetValue(name, out var playing)
            ? (new MusicChannels(Playing.Remove(name)), new MusicChange(name, playing, null))
            : (this, new MusicChange(name, null, null));
    }

    private static string Name(string value, string parameter)
    {
        ArgumentNullException.ThrowIfNull(value, parameter);
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
            throw new ArgumentException("It may not be empty.", parameter);
        return trimmed;
    }
}
