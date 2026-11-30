namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The highway's cross-section, in metres: its lanes side by side around the spine, a shoulder on either side, and a
/// wall beyond each shoulder. Lane 0 is nearest the camera (screen down); the last lane is furthest (screen up).
/// </summary>
public sealed record HighwayLayout
{
    /// <summary>How many lanes the highway has, all running the same way.</summary>
    public int LaneCount { get; init; } = 4;

    /// <summary>How wide one lane is.</summary>
    public float LaneWidth { get; init; } = 3.6f;

    /// <summary>The paved strip between the outer lanes and the walls.</summary>
    public float ShoulderWidth { get; init; } = 1.2f;

    /// <summary>How tall the walls are.</summary>
    public float WallHeight { get; init; } = 1.1f;

    /// <summary>How thick the walls are.</summary>
    public float WallThickness { get; init; } = 0.5f;

    /// <summary>How deep the deck the road is built on hangs below the road.</summary>
    public float DeckDepth { get; init; } = 2.5f;

    /// <summary>How tall the glowing trim along the bottom of the deck's sides is.</summary>
    public float TrimHeight { get; init; } = 0.25f;

    /// <summary>How wide the painted lane lines are.</summary>
    public float LineWidth { get; init; } = 0.15f;

    /// <summary>How long one dash of the lines between lanes is.</summary>
    public float DashLength { get; init; } = 3f;

    /// <summary>The space between two dashes.</summary>
    public float DashGap { get; init; } = 9f;

    /// <summary>The width of every lane together.</summary>
    public float RoadWidth => LaneCount * LaneWidth;

    /// <summary>The distance from the spine to the inner face of either wall.</summary>
    public float HalfWidth => RoadWidth / 2 + ShoulderWidth;

    /// <summary>How far to the side of the spine the middle of <paramref name="lane"/> is; positive is screen up.</summary>
    public float LaneOffset(int lane) => (Math.Clamp(lane, 0, LaneCount - 1) - (LaneCount - 1) / 2f) * LaneWidth;

    /// <summary>The lane whose middle is nearest to <paramref name="offset"/>.</summary>
    public int LaneAt(float offset) =>
        Math.Clamp((int)MathF.Round(offset / LaneWidth + (LaneCount - 1) / 2f), 0, LaneCount - 1);

    /// <summary>This layout with every value in a range the highway can be built with.</summary>
    public HighwayLayout Sanitized() => this with
    {
        LaneCount = Math.Max(LaneCount, 1),
        LaneWidth = MathF.Max(LaneWidth, 0.5f),
        ShoulderWidth = MathF.Max(ShoulderWidth, 0),
        WallHeight = MathF.Max(WallHeight, 0.1f),
        WallThickness = MathF.Max(WallThickness, 0.05f),
        DeckDepth = MathF.Max(DeckDepth, 0.05f),
        TrimHeight = MathF.Max(TrimHeight, 0),
        LineWidth = MathF.Max(LineWidth, 0.01f),
        DashLength = MathF.Max(DashLength, 0.1f),
        DashGap = MathF.Max(DashGap, 0.1f),
    };
}
