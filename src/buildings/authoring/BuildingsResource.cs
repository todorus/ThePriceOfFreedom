#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Buildings.Models;

namespace InteractiveFiction.Buildings.Authoring;

/// <summary>
/// How the city's buildings are generated, authored as a <c>.tres</c>. Lengths are in map units. A
/// <c>BuildingsNode</c> builds its city from it with <see cref="BuildingGenerator"/>; the same settings on the same
/// map always give the same city, so change <see cref="Seed"/> to try another.
/// </summary>
[Tool]
[GlobalClass]
public partial class BuildingsResource : Resource
{
    private static readonly BuildingSettings Defaults = new();

    private int _seed = Defaults.Seed;
    private int _districtCount = Defaults.DistrictCount;
    private int _growPasses = Defaults.GrowPasses;
    private float _minLot = Defaults.MinLot;
    private float _maxLot = Defaults.MaxLot;
    private float _lotJitter = Defaults.LotJitter;
    private float _maxAspect = Defaults.MaxAspect;
    private float _angleJitter = Defaults.AngleJitter;
    private float _minSide = Defaults.MinSide;
    private float _maxSide = Defaults.MaxSide;
    private float _roadMargin = Defaults.RoadMargin;
    private float _limitMargin = Defaults.LimitMargin;
    private float _gap = Defaults.Gap;
    private float _minHeight = Defaults.MinHeight;
    private float _maxHeight = Defaults.MaxHeight;

    /// <summary>Picks one city out of every city these settings can give.</summary>
    [ExportCategory("Generation")]
    [Export]
    public int Seed
    {
        get => _seed;
        set => Set(ref _seed, value);
    }

    /// <summary>How many districts the city has; each has its own lot size and height, so buildings of a kind cluster.</summary>
    [Export(PropertyHint.Range, "1,64,1,or_greater")]
    public int DistrictCount
    {
        get => _districtCount;
        set => Set(ref _districtCount, value);
    }

    /// <summary>How many times every building grows into the space around it; 0 leaves the lots' rectangles as they are.</summary>
    [Export(PropertyHint.Range, "0,6,1")]
    public int GrowPasses
    {
        get => _growPasses;
        set => Set(ref _growPasses, value);
    }

    /// <summary>The radius of the smallest lot a building stands on, before jitter, in map units.</summary>
    [ExportCategory("Lots")]
    [Export(PropertyHint.Range, "0.005,1,0.005,or_greater")]
    public float MinLot
    {
        get => _minLot;
        set => Set(ref _minLot, value);
    }

    /// <summary>The radius of the largest lot, before jitter, in map units.</summary>
    [Export(PropertyHint.Range, "0.005,1,0.005,or_greater")]
    public float MaxLot
    {
        get => _maxLot;
        set => Set(ref _maxLot, value);
    }

    /// <summary>How much a lot's radius strays from its district's: 0.3 is ±30%.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.05")]
    public float LotJitter
    {
        get => _lotJitter;
        set => Set(ref _lotJitter, value);
    }

    /// <summary>The longest side over the shortest a building may have.</summary>
    [Export(PropertyHint.Range, "1,8,0.1,or_greater")]
    public float MaxAspect
    {
        get => _maxAspect;
        set => Set(ref _maxAspect, value);
    }

    /// <summary>How far, in radians, a building may turn away from the road nearest to it.</summary>
    [Export(PropertyHint.Range, "0,0.8,0.01")]
    public float AngleJitter
    {
        get => _angleJitter;
        set => Set(ref _angleJitter, value);
    }

    /// <summary>The shortest side a building may have; smaller ones are left out.</summary>
    [Export(PropertyHint.Range, "0.005,1,0.005,or_greater")]
    public float MinSide
    {
        get => _minSide;
        set => Set(ref _minSide, value);
    }

    /// <summary>The longest side a building may grow to.</summary>
    [Export(PropertyHint.Range, "0.01,2,0.01,or_greater")]
    public float MaxSide
    {
        get => _maxSide;
        set => Set(ref _maxSide, value);
    }

    /// <summary>How far buildings stay from the middle of every road.</summary>
    [ExportCategory("Clearance")]
    [Export(PropertyHint.Range, "0,0.5,0.005,or_greater")]
    public float RoadMargin
    {
        get => _roadMargin;
        set => Set(ref _roadMargin, value);
    }

    /// <summary>How far buildings stay inside the city limits.</summary>
    [Export(PropertyHint.Range, "0,0.5,0.005,or_greater")]
    public float LimitMargin
    {
        get => _limitMargin;
        set => Set(ref _limitMargin, value);
    }

    /// <summary>The space left between two buildings.</summary>
    [Export(PropertyHint.Range, "0,0.2,0.005,or_greater")]
    public float Gap
    {
        get => _gap;
        set => Set(ref _gap, value);
    }

    /// <summary>The lowest a building may be.</summary>
    [ExportCategory("Heights")]
    [Export(PropertyHint.Range, "0,2,0.01,or_greater")]
    public float MinHeight
    {
        get => _minHeight;
        set => Set(ref _minHeight, value);
    }

    /// <summary>The highest a building may be; most stay well below it, and the tallest stand in the tallest districts.</summary>
    [Export(PropertyHint.Range, "0,4,0.01,or_greater")]
    public float MaxHeight
    {
        get => _maxHeight;
        set => Set(ref _maxHeight, value);
    }

    /// <summary>The runtime settings these describe.</summary>
    public BuildingSettings ToBuildingSettings() => new()
    {
        Seed = Seed,
        DistrictCount = DistrictCount,
        GrowPasses = GrowPasses,
        MinLot = MinLot,
        MaxLot = MaxLot,
        LotJitter = LotJitter,
        MaxAspect = MaxAspect,
        AngleJitter = AngleJitter,
        MinSide = MinSide,
        MaxSide = MaxSide,
        RoadMargin = RoadMargin,
        LimitMargin = LimitMargin,
        Gap = Gap,
        MinHeight = MinHeight,
        MaxHeight = MaxHeight,
    };

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
