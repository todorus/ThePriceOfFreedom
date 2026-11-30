using System.Collections.Immutable;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// Reads ink tags written as <c>key: value</c>, such as <c>#bark: mild_surprise</c>. The story knows no key: a feature
/// asks for its own.
/// </summary>
/// <remarks>
/// The key is everything before the first colon, matched without regard to capitalisation; the value is everything
/// after it. Both are trimmed, so <c>bark:calm</c>, <c>bark: calm</c> and <c>BARK : calm</c> are the same. A tag that is
/// only the key, such as <c>#bark</c>, has the empty value.
/// </remarks>
public static class StoryTags
{
    /// <summary>The values of every tag with the key, in the order of the tags.</summary>
    /// <param name="tags">A line's or a choice's tags, as the story read them.</param>
    /// <param name="key">The key to look for, e.g. <c>bark</c>.</param>
    public static ImmutableList<string> Values(IEnumerable<string> tags, string key)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var values = ImmutableList.CreateBuilder<string>();
        foreach (var tag in tags)
        {
            if (tag is null)
                continue;
            var colon = tag.IndexOf(':');
            var tagKey = colon < 0 ? tag : tag[..colon];
            if (string.Equals(tagKey.Trim(), key.Trim(), StringComparison.OrdinalIgnoreCase))
                values.Add(colon < 0 ? "" : tag[(colon + 1)..].Trim());
        }
        return values.ToImmutable();
    }
}
