using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>What a stretch of road is for.</summary>
public enum SectionRole
{
    /// <summary>The full-width highway between a join and the next split.</summary>
    Trunk = 0,

    /// <summary>One fork of a split, half as wide, from the split to where it joins a full highway again.</summary>
    Branch = 1,

    /// <summary>A road that comes in from out of sight and merges with a branch.</summary>
    Feeder = 2,
}

/// <summary>How a branch becomes a full-width highway again.</summary>
public enum JoinKind
{
    /// <summary>It widens: new lanes open beside it.</summary>
    Widen = 0,

    /// <summary>Another road, as wide as the branch, comes in beside it, with its traffic.</summary>
    Merge = 1,
}

/// <summary>
/// A stretch of road the bike or the traffic drives on: its frame, its lanes and where it lies along the route.
/// </summary>
/// <param name="Id">Tells it apart from every other section of the drive.</param>
/// <param name="Role">What it is for.</param>
/// <param name="Frame">Its spine, the way the journey drives it.</param>
/// <param name="Lanes">How many lanes it has, side by side around its spine; lane 0 is nearest the camera.</param>
/// <param name="PathStart">
/// The path distance of its start: how far along the route, from where the bike started, it begins. The path distance
/// of a point on it is this plus how far into it the point is.
/// </param>
/// <param name="LaneStarts">How far into the section each lane begins: 0 for most, further for a lane that opens up.</param>
public sealed record RoadSection(
    int Id,
    SectionRole Role,
    RoadFrame Frame,
    int Lanes,
    float PathStart,
    ImmutableArray<float> LaneStarts)
{
    /// <summary>
    /// The track every lane is part of: the single line of lanes it carries on from and into, through every section, as
    /// the traffic drives it. A lane that opens up, or a road that merges in, starts a track of its own.
    /// </summary>
    public ImmutableArray<int> Tracks { get; init; } = [];

    /// <summary>The track <paramref name="lane"/> is part of.</summary>
    public int TrackOf(int lane) => Tracks.IsDefaultOrEmpty || lane < 0 || lane >= Tracks.Length ? -1 : Tracks[lane];

    /// <summary>How long the section is.</summary>
    public float Length => Frame.Length;

    /// <summary>The path distance of its end.</summary>
    public float PathEnd => PathStart + Length;

    /// <summary>How far to the side of the spine the middle of <paramref name="lane"/> is.</summary>
    public float LaneOffset(HighwayLayout layout, int lane) => (layout with { LaneCount = Lanes }).LaneOffset(lane);

    /// <summary>The lane whose middle is nearest to <paramref name="offset"/>.</summary>
    public int LaneAt(HighwayLayout layout, float offset) => (layout with { LaneCount = Lanes }).LaneAt(offset);

    /// <summary>How far into the section <paramref name="lane"/> begins.</summary>
    public float LaneStart(int lane) => LaneStarts.IsDefaultOrEmpty || lane < 0 || lane >= LaneStarts.Length ? 0 : LaneStarts[lane];

    /// <summary>How far from the spine to the outer face of either wall.</summary>
    public float Reach(HighwayLayout layout) => Lanes * layout.LaneWidth / 2 + layout.ShoulderWidth + layout.WallThickness;
}

/// <summary>Where one lane carries on: the lane of the section it runs into.</summary>
public readonly record struct LaneLink(int FromSection, int FromLane, int ToSection, int ToLane);

/// <summary>A place on the route: a section, how far into it, how far to its side, and its path distance.</summary>
public readonly record struct RoutePoint(int Section, float T, float Offset, float Path);

/// <summary>
/// A split: a full-width section ends and its lanes divide between two branches, the near one bending towards screen
/// down and the far one towards screen up.
/// </summary>
/// <param name="Id">Tells it apart from every other split of the drive.</param>
/// <param name="SplitIndex">Which split of the <see cref="RoutePlan"/> it is.</param>
/// <param name="DetourDepth">How many detours deep the bike is when it comes here: 0 on the main route.</param>
/// <param name="Correct">The branch that goes (back) to the main route.</param>
/// <param name="Path">The path distance where the road splits.</param>
/// <param name="Parent">The section that ends here.</param>
/// <param name="Zone">The frame both branches are laid out around until they part.</param>
/// <param name="ZoneNose">How far into <paramref name="Zone"/> the branches' walls meet, so they are apart.</param>
/// <param name="Near">The branch of the near lanes.</param>
/// <param name="Far">The branch of the far lanes.</param>
public sealed record Fork(
    int Id,
    int SplitIndex,
    int DetourDepth,
    ForkSide Correct,
    float Path,
    int Parent,
    RoadFrame Zone,
    float ZoneNose,
    ForkBranch Near,
    ForkBranch Far)
{
    /// <summary>
    /// How much further apart the branches end than they start. Around <see cref="Zone"/> each branch's spine runs half
    /// the branch's width from the middle at the split, and this much further out at the zone's end.
    /// </summary>
    public float Spread { get; init; }

    /// <summary>Where the spine of the branch on <paramref name="side"/> runs, around <see cref="Zone"/>.</summary>
    public Taper Centre(ForkSide side, HighwayLayout layout)
    {
        var g = side.Sign();
        var width = layout.LaneCount / 2 * layout.LaneWidth;
        return new Taper(g * width / 2, g * (width / 2 + Spread / 2), 0, Zone.Length);
    }

    /// <summary>The branch the bike took; none until it has.</summary>
    public ForkSide? Taken { get; init; }

    /// <summary>The branch on <paramref name="side"/>.</summary>
    public ForkBranch Branch(ForkSide side) => side == ForkSide.Near ? Near : Far;

    /// <summary>The side whose branch is <paramref name="section"/>, if either is.</summary>
    public ForkSide? SideOf(int section) =>
        section == Near.Section ? ForkSide.Near : section == Far.Section ? ForkSide.Far : null;
}

/// <summary>One branch of a <see cref="Fork"/>.</summary>
/// <param name="Section">The branch itself.</param>
/// <param name="Nose">How far into the branch its wall meets the other branch's, so the bike is on it for good.</param>
/// <param name="Join">How it becomes a full-width highway again at its end.</param>
/// <param name="Feeder">The road that merges with it, for a <see cref="JoinKind.Merge"/>.</param>
public sealed record ForkBranch(int Section, float Nose, JoinKind Join, int? Feeder);
