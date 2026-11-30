#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlipsAndBlops.ArtPipeline.Models;

/// <summary>What a set of assets' statuses add up to, for showing a selection or a whole project at a glance.</summary>
public static class ArtStatusSummary
{
    /// <summary>The status every one of them has, or <c>null</c> when they differ or there are none.</summary>
    public static ArtStatus? Shared(IEnumerable<ArtStatus> statuses)
    {
        ArtStatus? shared = null;
        foreach (var status in statuses)
        {
            if (shared is { } seen && seen != status)
                return null;
            shared = status;
        }
        return shared;
    }

    /// <summary>How many have each status, in <see cref="ArtStatus"/> order, listing statuses none have as zero.</summary>
    public static IReadOnlyList<KeyValuePair<ArtStatus, int>> Count(IEnumerable<ArtStatus> statuses)
    {
        var counts = Enum.GetValues<ArtStatus>().ToDictionary(status => status, _ => 0);
        foreach (var status in statuses)
            counts[status]++;
        return counts.OrderBy(count => count.Key).ToList();
    }
}
