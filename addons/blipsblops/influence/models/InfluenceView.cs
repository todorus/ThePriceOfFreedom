using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BlipsAndBlops.Influence;

/// <summary>
/// A cached merge of source layers that remembers exactly which layer instances it was built from.
/// </summary>
/// <remarks>
/// Source layers are expensive and refreshed individually; views are cheap and are re-merged only
/// after their sources have been refreshed. <see cref="Remerge"/> returns the same view while its
/// dependency keys and every source instance are unchanged, so a refresh that touches one unit only
/// re-merges the views that depend on that unit.
/// </remarks>
public sealed class InfluenceView<TKey, TSource, TResult>
    where TKey : notnull
    where TSource : class
{
    private readonly ImmutableArray<TSource> _sources;

    /// <summary>The source layer keys, in merge order.</summary>
    public ImmutableArray<TKey> Dependencies { get; }

    public TResult Result { get; }

    private InfluenceView(ImmutableArray<TKey> dependencies, ImmutableArray<TSource> sources, TResult result)
    {
        Dependencies = dependencies;
        _sources = sources;
        Result = result;
    }

    /// <summary>Merges the <paramref name="dependencies"/>' layers, looked up in <paramref name="layers"/>.</summary>
    public static InfluenceView<TKey, TSource, TResult> Merge(
        IEnumerable<TKey> dependencies,
        IReadOnlyDictionary<TKey, TSource> layers,
        Func<IReadOnlyList<TSource>, TResult> merge)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(merge);
        var keys = dependencies.ToImmutableArray();
        var sources = keys.Select(key => layers.TryGetValue(key, out var layer)
                ? layer
                : throw new KeyNotFoundException($"View dependency {key} has no source layer."))
            .ToImmutableArray();
        return new InfluenceView<TKey, TSource, TResult>(keys, sources, merge(sources));
    }

    /// <summary>
    /// This view when <paramref name="dependencies"/> match and every source is the same instance it
    /// was merged from; otherwise a fresh merge.
    /// </summary>
    public InfluenceView<TKey, TSource, TResult> Remerge(
        IEnumerable<TKey> dependencies,
        IReadOnlyDictionary<TKey, TSource> layers,
        Func<IReadOnlyList<TSource>, TResult> merge)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(layers);
        var keys = dependencies.ToImmutableArray();
        if (keys.Length == Dependencies.Length && keys.SequenceEqual(Dependencies))
        {
            var unchanged = true;
            for (var index = 0; index < keys.Length && unchanged; index++)
                unchanged = layers.TryGetValue(keys[index], out var layer) && ReferenceEquals(layer, _sources[index]);
            if (unchanged)
                return this;
        }
        return Merge(keys, layers, merge);
    }
}
