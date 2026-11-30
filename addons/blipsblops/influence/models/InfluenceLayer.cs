using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BlipsAndBlops.Influence;

/// <summary>An immutable sparse field with deterministic location enumeration.</summary>
public sealed class InfluenceLayer<TLocation, TValue> : IEnumerable<KeyValuePair<TLocation, TValue>>
    where TLocation : notnull
{
    private readonly ImmutableDictionary<TLocation, TValue> _values;

    public IEqualityComparer<TLocation> EqualityComparer { get; }
    public IComparer<TLocation> OrderingComparer { get; }
    public ImmutableList<TLocation> Locations { get; }
    public int Count => _values.Count;
    public IReadOnlyDictionary<TLocation, TValue> Values => _values;

    public InfluenceLayer(
        IEnumerable<KeyValuePair<TLocation, TValue>> values,
        IEqualityComparer<TLocation> equalityComparer,
        IComparer<TLocation> orderingComparer)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(equalityComparer);
        ArgumentNullException.ThrowIfNull(orderingComparer);

        EqualityComparer = equalityComparer;
        OrderingComparer = orderingComparer;
        var builder = ImmutableDictionary.CreateBuilder<TLocation, TValue>(equalityComparer);
        foreach (var pair in values)
        {
            if (!builder.TryAdd(pair.Key, pair.Value))
                throw new ArgumentException("An influence layer cannot contain a location twice.", nameof(values));
        }

        _values = builder.ToImmutable();
        Locations = _values.Keys.OrderBy(location => location, orderingComparer).ToImmutableList();
    }

    public static InfluenceLayer<TLocation, TValue> Empty(
        IEqualityComparer<TLocation> equalityComparer,
        IComparer<TLocation> orderingComparer) =>
        new([], equalityComparer, orderingComparer);

    public bool Contains(TLocation location) => _values.ContainsKey(location);

    public bool TryGetValue(TLocation location, out TValue value) =>
        _values.TryGetValue(location, out value!);

    public TValue this[TLocation location] => _values[location];

    public InfluenceLayer<TLocation, TResult> Select<TResult>(
        Func<TLocation, TValue, TResult> projection)
    {
        ArgumentNullException.ThrowIfNull(projection);
        return new InfluenceLayer<TLocation, TResult>(
            this.Select(pair => new KeyValuePair<TLocation, TResult>(
                pair.Key,
                projection(pair.Key, pair.Value))),
            EqualityComparer,
            OrderingComparer);
    }

    public static InfluenceLayer<TLocation, TValue> Merge(
        IEnumerable<InfluenceLayer<TLocation, TValue>> layers,
        IEqualityComparer<TLocation> equalityComparer,
        IComparer<TLocation> orderingComparer,
        Func<TLocation, IReadOnlyList<TValue>, TValue> reducer)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(equalityComparer);
        ArgumentNullException.ThrowIfNull(orderingComparer);
        ArgumentNullException.ThrowIfNull(reducer);

        var grouped = new Dictionary<TLocation, List<TValue>>(equalityComparer);
        foreach (var layer in layers)
        {
            ArgumentNullException.ThrowIfNull(layer);
            foreach (var pair in layer)
            {
                if (!grouped.TryGetValue(pair.Key, out var values))
                    grouped.Add(pair.Key, values = []);
                values.Add(pair.Value);
            }
        }

        return new InfluenceLayer<TLocation, TValue>(
            grouped.Select(pair => new KeyValuePair<TLocation, TValue>(
                pair.Key,
                reducer(pair.Key, pair.Value))),
            equalityComparer,
            orderingComparer);
    }

    public IEnumerator<KeyValuePair<TLocation, TValue>> GetEnumerator()
    {
        foreach (var location in Locations)
            yield return new KeyValuePair<TLocation, TValue>(location, _values[location]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
