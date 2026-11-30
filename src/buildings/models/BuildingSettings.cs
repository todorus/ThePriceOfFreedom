namespace InteractiveFiction.Buildings.Models;

/// <summary>
/// How <see cref="BuildingGenerator"/> fills a city with buildings. Lengths are in map units. The same settings, the
/// same network and the same limits always give the same city.
/// </summary>
public sealed record BuildingSettings
{
    /// <summary>Picks one city out of every city these settings can give.</summary>
    public int Seed { get; init; }

    /// <summary>
    /// How many districts the city has. Each district has its own lot size and height, so buildings of a kind cluster:
    /// small towers in one place, big low halls in another.
    /// </summary>
    public int DistrictCount { get; init; } = 10;

    /// <summary>The radius of the smallest lot a building stands on, before jitter.</summary>
    public float MinLot { get; init; } = 0.06f;

    /// <summary>The radius of the largest lot, before jitter.</summary>
    public float MaxLot { get; init; } = 0.2f;

    /// <summary>How much a lot's radius strays from its district's, as a fraction: 0.3 is ±30%.</summary>
    public float LotJitter { get; init; } = 0.3f;

    /// <summary>The longest side over the shortest a building may have.</summary>
    public float MaxAspect { get; init; } = 3f;

    /// <summary>How far, in radians, a building may turn away from the road nearest to it.</summary>
    public float AngleJitter { get; init; } = 0.05f;

    /// <summary>How far buildings stay from the middle of every road.</summary>
    public float RoadMargin { get; init; } = 0.08f;

    /// <summary>How far buildings stay inside the city limits.</summary>
    public float LimitMargin { get; init; } = 0.03f;

    /// <summary>The space left between two buildings.</summary>
    public float Gap { get; init; } = 0.025f;

    /// <summary>The shortest side a building may have; smaller ones are left out.</summary>
    public float MinSide { get; init; } = 0.04f;

    /// <summary>The longest side a building may grow to.</summary>
    public float MaxSide { get; init; } = 0.5f;

    /// <summary>How many times every building tries to grow into the space around it.</summary>
    public int GrowPasses { get; init; } = 2;

    /// <summary>The lowest a building may be.</summary>
    public float MinHeight { get; init; } = 0.05f;

    /// <summary>The highest a building may be. Most stay well below it; the tallest stand in the tallest districts.</summary>
    public float MaxHeight { get; init; } = 0.6f;

    /// <summary>These settings with every value in a range the generator can work with.</summary>
    public BuildingSettings Sanitized()
    {
        var minLot = MathF.Max(MinLot, 0.001f);
        var minSide = MathF.Max(MinSide, 0.001f);
        var minHeight = MathF.Max(MinHeight, 0);
        return this with
        {
            DistrictCount = Math.Max(DistrictCount, 1),
            MinLot = minLot,
            MaxLot = MathF.Max(MaxLot, minLot),
            LotJitter = Math.Clamp(LotJitter, 0, 0.9f),
            MaxAspect = MathF.Max(MaxAspect, 1),
            AngleJitter = MathF.Max(AngleJitter, 0),
            RoadMargin = MathF.Max(RoadMargin, 0),
            LimitMargin = MathF.Max(LimitMargin, 0),
            Gap = MathF.Max(Gap, 0),
            MinSide = minSide,
            MaxSide = MathF.Max(MaxSide, minSide),
            GrowPasses = Math.Max(GrowPasses, 0),
            MinHeight = minHeight,
            MaxHeight = MathF.Max(MaxHeight, minHeight),
        };
    }
}
