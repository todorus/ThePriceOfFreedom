using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How often each type of traffic car appears. Each weight is a type's share relative to the others: weights 3 and 1
/// make three in four cars the first type. A car's type depends only on its id and the traffic seed, so a car keeps its
/// type for as long as it exists, and the same formation always gets the same cars.
/// </summary>
public sealed record TrafficCarMix(ImmutableArray<float> Weights)
{
    /// <summary>Whether no type can be picked: no weight is positive and finite.</summary>
    public bool IsEmpty => !(Usable.Sum() is > 0 and < double.PositiveInfinity);

    /// <summary>The index of the type car <paramref name="id"/> is, or <c>null</c> when no type can be picked.</summary>
    public int? Pick(TrafficCarId id, int seed)
    {
        var weights = Usable.ToArray();
        var total = weights.Sum();
        if (total is not (> 0 and < double.PositiveInfinity))
            return null;
        var target = Unit(id, seed) * total;
        var last = -1;
        for (var index = 0; index < weights.Length; index++)
        {
            if (weights[index] <= 0)
                continue;
            last = index;
            target -= weights[index];
            if (target < 0)
                return index;
        }
        // Rounding can leave the target a hair above the total: it belongs to the last type that can be picked.
        return last;
    }

    private IEnumerable<double> Usable =>
        (Weights.IsDefault ? [] : Weights).Select(weight => float.IsFinite(weight) && weight > 0 ? (double)weight : 0);

    /// <summary>A uniform number in [0, 1) for the car, mixed from its id and the seed (SplitMix64 finalizer).</summary>
    private static double Unit(TrafficCarId id, int seed)
    {
        var x = Mix((ulong)(uint)seed ^ 0x9E3779B97F4A7C15UL);
        x = Mix(x ^ (ulong)(uint)id.Lane);
        x = Mix(x ^ (ulong)id.Slot);
        return (x >> 11) * (1.0 / (1UL << 53));
    }

    private static ulong Mix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }
}
