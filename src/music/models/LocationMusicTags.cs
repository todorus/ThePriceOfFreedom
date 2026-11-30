using System.Collections.Immutable;

namespace InteractiveFiction.Music.Models;

/// <summary>What a line asks of the location music: a track to play, or the track playing to stop.</summary>
public abstract record LocationMusicCue;

/// <summary>Play the location track registered under <paramref name="Id"/>, as written, e.g. <c>garage</c>.</summary>
public sealed record PlayTrack(string Id) : LocationMusicCue;

/// <summary>Fade out the location track playing, and play none: <c>#bgm_stop</c>.</summary>
public sealed record StopTrack : LocationMusicCue;

/// <summary>
/// What a line's tags ask of the location music, if anything, and warnings for the writer about <c>#bgm_</c> tags that
/// were not used.
/// </summary>
/// <param name="Cue">The cue; <c>null</c> when the line has no usable <c>#bgm_</c> tag.</param>
/// <param name="Warnings">Why a <c>#bgm_</c> tag was not used, in order; empty when every one was.</param>
public sealed record LocationMusicTagReading(LocationMusicCue? Cue, ImmutableList<string> Warnings)
{
    public bool Equals(LocationMusicTagReading? other) =>
        other is not null && Equals(Cue, other.Cue) && Warnings.SequenceEqual(other.Warnings);

    public override int GetHashCode() => HashCode.Combine(Cue, Warnings.Count);
}

/// <summary>
/// Reads a line's <c>#bgm_&lt;id&gt;</c> tag: <c>#bgm_garage</c> fades in the location track registered as
/// <c>garage</c>, and <c>#bgm_stop</c> fades out the one playing.
/// </summary>
/// <remarks>
/// The prefix <c>bgm_</c> is matched without regard to capitalisation, and the id is trimmed. <c>stop</c> is a keyword,
/// in any capitalisation, so no track can be called that. A line cues the music at most once: of several tags, the
/// first is used and the others are warned about. A tag with no id after the prefix is skipped with a warning. Whether
/// a track is registered under the id is for whoever plays it to tell: tracks are presentation data.
/// </remarks>
public static class LocationMusicTags
{
    /// <summary>The tag's prefix: <c>#bgm_&lt;id&gt;</c>.</summary>
    public const string Prefix = "bgm_";

    /// <summary>The keyword that stops the location music: <c>#bgm_stop</c>. No track may have this id.</summary>
    public const string StopId = "stop";

    /// <summary>Whether <paramref name="id"/> is the keyword <see cref="StopId"/>, in any capitalisation.</summary>
    public static bool IsStop(string id) => string.Equals(id.Trim(), StopId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The registered id <paramref name="id"/> names: the exact one, else the first that differs only in capitalisation;
    /// <c>null</c> for none, and always for the stop keyword.
    /// </summary>
    public static string? Find(string id, IEnumerable<string> registered)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(registered);

        var wanted = id.Trim();
        if (wanted.Length == 0 || IsStop(wanted))
            return null;
        var ids = registered.Where(track => track is not null && !IsStop(track)).ToList();
        return ids.FirstOrDefault(track => track == wanted) ??
               ids.FirstOrDefault(track => string.Equals(track, wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Reads the location music cue of a line.</summary>
    /// <param name="tags">The line's ink tags.</param>
    public static LocationMusicTagReading Read(IEnumerable<string> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);

        var warnings = ImmutableList.CreateBuilder<string>();
        var ids = new List<string>();
        foreach (var tag in tags)
        {
            if (tag is null)
                continue;
            var trimmed = tag.Trim();
            if (!trimmed.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            var id = trimmed[Prefix.Length..].Trim();
            if (id.Length == 0)
                warnings.Add($"The line has a \"#{trimmed}\" tag without an id (write \"#{Prefix}<id>\" or " +
                             $"\"#{Prefix}{StopId}\"); it is skipped.");
            else
                ids.Add(id);
        }

        if (ids.Count == 0)
            return new LocationMusicTagReading(null, warnings.ToImmutable());

        if (ids.Count > 1)
            warnings.Add($"The line has several location music tags (\"{string.Join("\", \"", ids.Select(id => Prefix + id))}\"); " +
                         $"only the first, \"{Prefix}{ids[0]}\", is used.");
        LocationMusicCue cue = IsStop(ids[0]) ? new StopTrack() : new PlayTrack(ids[0]);
        return new LocationMusicTagReading(cue, warnings.ToImmutable());
    }
}
