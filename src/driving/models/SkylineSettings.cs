namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How <see cref="Skyline"/> lines the highway with towers, in metres. The road is at height 0; the towers stand on
/// the ground far below it. The same settings on the same drive always give the same skyline.
/// </summary>
public sealed record SkylineSettings
{
    /// <summary>Picks one skyline out of every skyline these settings can give along the same highway.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>How long a block of towers is along the highway, before jitter.</summary>
    public float BlockLength { get; init; } = 110f;

    /// <summary>How much a block's length strays, as a fraction: 0.3 is ±30%.</summary>
    public float BlockJitter { get; init; } = 0.3f;

    /// <summary>How wide the cross streets between two blocks are.</summary>
    public float StreetWidth { get; init; } = 14f;

    /// <summary>How far past either end of the highway the blocks go on, so the view never runs out of city.</summary>
    public float EndPadding { get; init; } = 160f;

    /// <summary>The space between a wall's outer face and the nearest tower.</summary>
    public float Clearance { get; init; } = 4f;

    /// <summary>
    /// How deep the band of towers on the near side, between the highway and the camera, is. Past the camera they
    /// are never seen.
    /// </summary>
    public float NearDepth { get; init; } = 26f;

    /// <summary>How deep the band of towers on the far side, beyond the highway, is.</summary>
    public float FarDepth { get; init; } = 220f;

    /// <summary>How far below the road the ground the towers stand on is.</summary>
    public float GroundDepth { get; init; } = 160f;

    /// <summary>How far below the line of sight to the bottom of the highway's deck a near tower's roof stays.</summary>
    public float SightMargin { get; init; } = 1.5f;

    /// <summary>
    /// How much further below the line of sight a near tower's roof may stay, at random, so the roofs that reach it
    /// do not all line up.
    /// </summary>
    public float RoofJitter { get; init; } = 8f;

    /// <summary>The widest screen, width over height, the near towers keep out of the highway's way for.</summary>
    public float WidestScreen { get; init; } = 2.4f;

    /// <summary>The radius of the smallest lot a tower stands on, before jitter.</summary>
    public float MinLot { get; init; } = 7f;

    /// <summary>The radius of the largest lot, before jitter. A band never gets lots wider than half its depth.</summary>
    public float MaxLot { get; init; } = 20f;

    /// <summary>How much a lot's radius strays from its block's, as a fraction: 0.3 is ±30%.</summary>
    public float LotJitter { get; init; } = 0.3f;

    /// <summary>The longest side over the shortest a tower may have.</summary>
    public float MaxAspect { get; init; } = 2.5f;

    /// <summary>The space left between two towers.</summary>
    public float Gap { get; init; } = 3f;

    /// <summary>The shortest side a tower may have; smaller ones are left out.</summary>
    public float MinSide { get; init; } = 6f;

    /// <summary>The longest side a tower may grow to.</summary>
    public float MaxSide { get; init; } = 45f;

    /// <summary>How many times every tower tries to grow into the space around it.</summary>
    public int GrowPasses { get; init; } = 2;

    /// <summary>The lowest a tower may be, from the ground.</summary>
    public float MinHeight { get; init; } = 70f;

    /// <summary>The highest a tower may be, from the ground. Most stay well below it; the tallest stand in the tallest blocks.</summary>
    public float MaxHeight { get; init; } = 300f;

    /// <summary>These settings with every value in a range the skyline can work with.</summary>
    public SkylineSettings Sanitized() => this with
    {
        BlockLength = MathF.Max(BlockLength, 5),
        BlockJitter = Math.Clamp(BlockJitter, 0, 0.9f),
        StreetWidth = MathF.Max(StreetWidth, 0),
        EndPadding = MathF.Max(EndPadding, 0),
        Clearance = MathF.Max(Clearance, 0),
        NearDepth = MathF.Max(NearDepth, 0),
        FarDepth = MathF.Max(FarDepth, 0),
        GroundDepth = MathF.Max(GroundDepth, 0),
        SightMargin = MathF.Max(SightMargin, 0),
        RoofJitter = MathF.Max(RoofJitter, 0),
        WidestScreen = Math.Clamp(WidestScreen, 0.5f, 8),
        MinLot = MathF.Max(MinLot, 0.5f),
        MaxLot = MathF.Max(MaxLot, MathF.Max(MinLot, 0.5f)),
        LotJitter = Math.Clamp(LotJitter, 0, 0.9f),
        MaxAspect = MathF.Max(MaxAspect, 1),
        Gap = MathF.Max(Gap, 0),
        MinSide = MathF.Max(MinSide, 0.5f),
        MaxSide = MathF.Max(MaxSide, MathF.Max(MinSide, 0.5f)),
        GrowPasses = Math.Max(GrowPasses, 0),
        MinHeight = MathF.Max(MinHeight, 0),
        MaxHeight = MathF.Max(MaxHeight, MathF.Max(MinHeight, 0)),
    };
}
