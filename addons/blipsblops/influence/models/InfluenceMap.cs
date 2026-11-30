using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BlipsAndBlops.Influence;

/// <summary>An immutable, deterministically ordered collection of named influence layers.</summary>
public sealed class InfluenceMap<TLayerKey, TLocation, TValue>
    : IEnumerable<KeyValuePair<TLayerKey, InfluenceLayer<TLocation, TValue>>>
    where TLayerKey : notnull
    where TLocation : notnull
{
    private readonly ImmutableDictionary<TLayerKey, InfluenceLayer<TLocation, TValue>> _layers;

    public IEqualityComparer<TLayerKey> KeyEqualityComparer { get; }
    public IComparer<TLayerKey> KeyOrderingComparer { get; }
    public IEqualityComparer<TLocation> LocationEqualityComparer { get; }
    public IComparer<TLocation> LocationOrderingComparer { get; }
    public ImmutableList<TLayerKey> LayerKeys { get; }
    public int Count => _layers.Count;
    public IReadOnlyDictionary<TLayerKey, InfluenceLayer<TLocation, TValue>> Layers => _layers;

    public InfluenceMap(
        IEnumerable<KeyValuePair<TLayerKey, InfluenceLayer<TLocation, TValue>>> layers,
        IEqualityComparer<TLayerKey> keyEqualityComparer,
        IComparer<TLayerKey> keyOrderingComparer,
        IEqualityComparer<TLocation> locationEqualityComparer,
        IComparer<TLocation> locationOrderingComparer)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(keyEqualityComparer);
        ArgumentNullException.ThrowIfNull(keyOrderingComparer);
        ArgumentNullException.ThrowIfNull(locationEqualityComparer);
        ArgumentNullException.ThrowIfNull(locationOrderingComparer);

        KeyEqualityComparer = keyEqualityComparer;
        KeyOrderingComparer = keyOrderingComparer;
        LocationEqualityComparer = locationEqualityComparer;
        LocationOrderingComparer = locationOrderingComparer;

        var builder = ImmutableDictionary.CreateBuilder<TLayerKey, InfluenceLayer<TLocation, TValue>>(
            keyEqualityComparer);
        foreach (var pair in layers)
        {
            ArgumentNullException.ThrowIfNull(pair.Value);
            if (!builder.TryAdd(pair.Key, pair.Value))
                throw new ArgumentException("An influence map cannot contain a layer key twice.", nameof(layers));
        }

        _layers = builder.ToImmutable();
        LayerKeys = _layers.Keys.OrderBy(key => key, keyOrderingComparer).ToImmutableList();
    }

    public static InfluenceMap<TLayerKey, TLocation, TValue> Empty(
        IEqualityComparer<TLayerKey> keyEqualityComparer,
        IComparer<TLayerKey> keyOrderingComparer,
        IEqualityComparer<TLocation> locationEqualityComparer,
        IComparer<TLocation> locationOrderingComparer) =>
        new([], keyEqualityComparer, keyOrderingComparer, locationEqualityComparer, locationOrderingComparer);

    public bool ContainsLayer(TLayerKey key) => _layers.ContainsKey(key);

    public bool TryGetLayer(TLayerKey key, out InfluenceLayer<TLocation, TValue> layer) =>
        _layers.TryGetValue(key, out layer!);

    public InfluenceLayer<TLocation, TValue> this[TLayerKey key] => _layers[key];

    public InfluenceMap<TLayerKey, TLocation, TValue> Union(
        InfluenceMap<TLayerKey, TLocation, TValue> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new InfluenceMap<TLayerKey, TLocation, TValue>(
            this.Concat(other),
            KeyEqualityComparer,
            KeyOrderingComparer,
            LocationEqualityComparer,
            LocationOrderingComparer);
    }

    public InfluenceMap<TLayerKey, TLocation, TValue> SetLayer(
        TLayerKey key,
        InfluenceLayer<TLocation, TValue> layer)
    {
        ArgumentNullException.ThrowIfNull(layer);
        return new InfluenceMap<TLayerKey, TLocation, TValue>(
            _layers.SetItem(key, layer),
            KeyEqualityComparer,
            KeyOrderingComparer,
            LocationEqualityComparer,
            LocationOrderingComparer);
    }

    public InfluenceMap<TLayerKey, TLocation, TValue> RemoveLayer(TLayerKey key) =>
        new(
            _layers.Remove(key),
            KeyEqualityComparer,
            KeyOrderingComparer,
            LocationEqualityComparer,
            LocationOrderingComparer);

    public InfluenceMap<TLayerKey, TLocation, TValue> RemoveLayers(
        Func<TLayerKey, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return new InfluenceMap<TLayerKey, TLocation, TValue>(
            _layers.Where(pair => !predicate(pair.Key)),
            KeyEqualityComparer,
            KeyOrderingComparer,
            LocationEqualityComparer,
            LocationOrderingComparer);
    }

    public InfluenceLayer<TLocation, ImmutableList<InfluenceContribution<TLayerKey, TValue>>> Contributions(
        IEnumerable<TLayerKey> selectedLayerKeys) =>
        Collapse(selectedLayerKeys, (_, contributions) => contributions);

    public InfluenceLayer<TLocation, TResult> Collapse<TResult>(
        IEnumerable<TLayerKey> selectedLayerKeys,
        Func<TLocation, ImmutableList<InfluenceContribution<TLayerKey, TValue>>, TResult> reducer)
    {
        ArgumentNullException.ThrowIfNull(selectedLayerKeys);
        ArgumentNullException.ThrowIfNull(reducer);

        var selected = new HashSet<TLayerKey>(selectedLayerKeys, KeyEqualityComparer);
        var grouped = new Dictionary<TLocation, ImmutableList<InfluenceContribution<TLayerKey, TValue>>.Builder>(
            LocationEqualityComparer);

        foreach (var key in LayerKeys)
        {
            if (!selected.Contains(key))
                continue;
            foreach (var pair in _layers[key])
            {
                if (!grouped.TryGetValue(pair.Key, out var contributions))
                    grouped.Add(pair.Key, contributions = ImmutableList.CreateBuilder<InfluenceContribution<TLayerKey, TValue>>());
                contributions.Add(new InfluenceContribution<TLayerKey, TValue>(key, pair.Value));
            }
        }

        return new InfluenceLayer<TLocation, TResult>(
            grouped.Select(pair =>
            {
                var contributions = pair.Value.ToImmutable();
                return new KeyValuePair<TLocation, TResult>(pair.Key, reducer(pair.Key, contributions));
            }),
            LocationEqualityComparer,
            LocationOrderingComparer);
    }

    public IEnumerator<KeyValuePair<TLayerKey, InfluenceLayer<TLocation, TValue>>> GetEnumerator()
    {
        foreach (var key in LayerKeys)
            yield return new KeyValuePair<TLayerKey, InfluenceLayer<TLocation, TValue>>(key, _layers[key]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
