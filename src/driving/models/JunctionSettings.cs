namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How the road splits, merges and widens, in metres. The forks of a split part over <see cref="BranchLength"/>,
/// ending <see cref="Spread"/> further apart than they started, so the fork not taken is long out of sight when it
/// ends. A road that merges comes in over <see cref="FeederLength"/> from as far to the side.
/// </summary>
public sealed record JunctionSettings
{
    /// <summary>
    /// Picks how every branch joins up again out of every way these settings can give. Every drive gives it its own
    /// (<see cref="DriveSeedPart.Junction"/>).
    /// </summary>
    public int Seed { get; init; } = 1;

    /// <summary>How long a branch is, from the split to where it is a full-width highway again.</summary>
    public float BranchLength { get; init; } = 250f;

    /// <summary>How much further apart the two branches of a split end than they start.</summary>
    public float Spread { get; init; } = 90f;

    /// <summary>How long the road that merges with a branch comes in alongside it.</summary>
    public float FeederLength { get; init; } = 200f;

    /// <summary>How long a branch takes to widen to a full highway.</summary>
    public float WidenLength { get; init; } = 120f;

    /// <summary>How likely a branch is to join by merging with another road rather than by widening, from 0 to 1.</summary>
    public float MergeChance { get; init; } = 0.5f;

    /// <summary>
    /// How long a straight full-width stretch the road runs at least before it splits, so the lanes to take can be
    /// shown in time.
    /// </summary>
    public float Approach { get; init; } = 400f;

    /// <summary>These settings with every value in a range the road can be built with.</summary>
    public JunctionSettings Sanitized()
    {
        var branch = MathF.Max(BranchLength, 20);
        return this with
        {
            BranchLength = branch,
            Spread = MathF.Max(Spread, 10),
            FeederLength = Math.Clamp(FeederLength, 10, branch * 0.9f),
            WidenLength = MathF.Max(WidenLength, 1),
            MergeChance = Math.Clamp(MergeChance, 0, 1),
            Approach = MathF.Max(Approach, 0),
        };
    }

    /// <summary>
    /// How close together two splits may be at least, along the route: a branch (whose arc is a little longer than
    /// <see cref="BranchLength"/>), its widening and the approach to the next split.
    /// </summary>
    public float MinGap
    {
        get
        {
            var s = Sanitized();
            return s.BranchLength * 1.3f + s.WidenLength + s.Approach;
        }
    }
}

/// <summary>Everything <see cref="RouteGenerator"/> builds a drive's road with.</summary>
/// <param name="Spine">How the road weaves. Its length is ignored: the route says how long the road is.</param>
/// <param name="Layout">The full-width highway's cross-section.</param>
/// <param name="Junction">How the road splits, merges and widens.</param>
/// <param name="StartInset">How far behind where the bike starts the road begins.</param>
/// <param name="RunOut">How far past the target the road goes on.</param>
public sealed record RouteSettings(
    SpineSettings Spine,
    HighwayLayout Layout,
    JunctionSettings Junction,
    float StartInset,
    float RunOut)
{
    public static readonly RouteSettings Default = new(new(), new(), new(), 30, 500);
}
