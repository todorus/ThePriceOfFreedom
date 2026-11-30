#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>
/// How the drive's skyline is laid out, authored as a <c>.tres</c>: the blocks along the highway, the bands of towers
/// either side of it, the towers that fill them, and how far below the line of sight the near roofs stay. Lengths are
/// in metres. A <c>SkylineNode</c> lays the skyline out from it with <see cref="ToSkylineSettings"/>; the same settings
/// on the same drive always give the same skyline.
/// </summary>
[Tool]
[GlobalClass]
public partial class SkylineResource : Resource
{
    private static readonly SkylineSettings Defaults = new();

    private float _blockLength = Defaults.BlockLength;
    private float _blockJitter = Defaults.BlockJitter;
    private float _streetWidth = Defaults.StreetWidth;
    private float _endPadding = Defaults.EndPadding;
    private float _clearance = Defaults.Clearance;
    private float _nearDepth = Defaults.NearDepth;
    private float _farDepth = Defaults.FarDepth;
    private float _groundDepth = Defaults.GroundDepth;
    private float _sightMargin = Defaults.SightMargin;
    private float _roofJitter = Defaults.RoofJitter;
    private float _widestScreen = Defaults.WidestScreen;
    private float _minLot = Defaults.MinLot;
    private float _maxLot = Defaults.MaxLot;
    private float _lotJitter = Defaults.LotJitter;
    private float _maxAspect = Defaults.MaxAspect;
    private float _gap = Defaults.Gap;
    private float _minSide = Defaults.MinSide;
    private float _maxSide = Defaults.MaxSide;
    private int _growPasses = Defaults.GrowPasses;
    private float _minHeight = Defaults.MinHeight;
    private float _maxHeight = Defaults.MaxHeight;

    /// <summary>How long a block of towers is along the highway, before jitter.</summary>
    [ExportCategory("Blocks")]
    [Export(PropertyHint.Range, "5,500,1,or_greater,suffix:m")]
    public float BlockLength { get => _blockLength; set => Set(ref _blockLength, value); }

    /// <summary>How much a block's length strays, as a fraction: 0.3 is ±30%.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.05")]
    public float BlockJitter { get => _blockJitter; set => Set(ref _blockJitter, value); }

    /// <summary>How wide the cross streets between two blocks are.</summary>
    [Export(PropertyHint.Range, "0,100,0.5,or_greater,suffix:m")]
    public float StreetWidth { get => _streetWidth; set => Set(ref _streetWidth, value); }

    /// <summary>How far past either end of the highway the blocks go on.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float EndPadding { get => _endPadding; set => Set(ref _endPadding, value); }

    /// <summary>The space between a wall's outer face and the nearest tower.</summary>
    [ExportCategory("Bands")]
    [Export(PropertyHint.Range, "0,100,0.5,or_greater,suffix:m")]
    public float Clearance { get => _clearance; set => Set(ref _clearance, value); }

    /// <summary>How deep the band of towers between the highway and the camera is; past the camera none are seen.</summary>
    [Export(PropertyHint.Range, "0,200,0.5,or_greater,suffix:m")]
    public float NearDepth { get => _nearDepth; set => Set(ref _nearDepth, value); }

    /// <summary>How deep the band of towers beyond the highway is.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float FarDepth { get => _farDepth; set => Set(ref _farDepth, value); }

    /// <summary>How far below the road the ground the towers stand on is.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float GroundDepth { get => _groundDepth; set => Set(ref _groundDepth, value); }

    /// <summary>How far below the line of sight to the bottom of the highway's deck a near roof stays.</summary>
    [ExportCategory("Sight")]
    [Export(PropertyHint.Range, "0,20,0.1,or_greater,suffix:m")]
    public float SightMargin { get => _sightMargin; set => Set(ref _sightMargin, value); }

    /// <summary>How much further below the line of sight a near roof may stay, at random, so they do not line up.</summary>
    [Export(PropertyHint.Range, "0,50,0.5,or_greater,suffix:m")]
    public float RoofJitter { get => _roofJitter; set => Set(ref _roofJitter, value); }

    /// <summary>The widest screen, width over height, the near roofs keep out of the highway's way for.</summary>
    [Export(PropertyHint.Range, "1,4,0.05")]
    public float WidestScreen { get => _widestScreen; set => Set(ref _widestScreen, value); }

    /// <summary>The radius of the smallest lot a tower stands on, before jitter.</summary>
    [ExportCategory("Towers")]
    [Export(PropertyHint.Range, "0.5,100,0.5,or_greater,suffix:m")]
    public float MinLot { get => _minLot; set => Set(ref _minLot, value); }

    /// <summary>The radius of the largest lot, before jitter; a band never gets lots wider than half its depth.</summary>
    [Export(PropertyHint.Range, "0.5,200,0.5,or_greater,suffix:m")]
    public float MaxLot { get => _maxLot; set => Set(ref _maxLot, value); }

    /// <summary>How much a lot's radius strays from its block's, as a fraction: 0.3 is ±30%.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.05")]
    public float LotJitter { get => _lotJitter; set => Set(ref _lotJitter, value); }

    /// <summary>The longest side over the shortest a tower may have.</summary>
    [Export(PropertyHint.Range, "1,8,0.1,or_greater")]
    public float MaxAspect { get => _maxAspect; set => Set(ref _maxAspect, value); }

    /// <summary>The space left between two towers.</summary>
    [Export(PropertyHint.Range, "0,50,0.5,or_greater,suffix:m")]
    public float Gap { get => _gap; set => Set(ref _gap, value); }

    /// <summary>The shortest side a tower may have; smaller ones are left out.</summary>
    [Export(PropertyHint.Range, "0.5,100,0.5,or_greater,suffix:m")]
    public float MinSide { get => _minSide; set => Set(ref _minSide, value); }

    /// <summary>The longest side a tower may grow to.</summary>
    [Export(PropertyHint.Range, "1,300,1,or_greater,suffix:m")]
    public float MaxSide { get => _maxSide; set => Set(ref _maxSide, value); }

    /// <summary>How many times every tower grows into the space around it; 0 leaves the lots' rectangles as they are.</summary>
    [Export(PropertyHint.Range, "0,6,1")]
    public int GrowPasses { get => _growPasses; set => Set(ref _growPasses, value); }

    /// <summary>The lowest a tower may be, from the ground.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float MinHeight { get => _minHeight; set => Set(ref _minHeight, value); }

    /// <summary>The highest a tower may be, from the ground; most stay well below it.</summary>
    [Export(PropertyHint.Range, "0,2000,1,or_greater,suffix:m")]
    public float MaxHeight { get => _maxHeight; set => Set(ref _maxHeight, value); }

    /// <summary>The runtime settings these describe.</summary>
    public SkylineSettings ToSkylineSettings() => new()
    {
        BlockLength = BlockLength,
        BlockJitter = BlockJitter,
        StreetWidth = StreetWidth,
        EndPadding = EndPadding,
        Clearance = Clearance,
        NearDepth = NearDepth,
        FarDepth = FarDepth,
        GroundDepth = GroundDepth,
        SightMargin = SightMargin,
        RoofJitter = RoofJitter,
        WidestScreen = WidestScreen,
        MinLot = MinLot,
        MaxLot = MaxLot,
        LotJitter = LotJitter,
        MaxAspect = MaxAspect,
        Gap = Gap,
        MinSide = MinSide,
        MaxSide = MaxSide,
        GrowPasses = GrowPasses,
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
