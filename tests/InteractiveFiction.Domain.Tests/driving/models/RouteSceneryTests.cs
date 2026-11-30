using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

/// <summary>The skyline and the gantries along a road that splits.</summary>
public sealed class RouteSceneryTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default with
    {
        Junction = new JunctionSettings { MergeChance = 0.5f },
    };

    private static readonly RoutePlan Plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap,
        [new(1200, ForkSide.Far), new(2600, ForkSide.Near)]);

    private static readonly SkylineSettings Skyline = new();

    private static Drive Start(TravelDirection direction = TravelDirection.Right) => Drive.Generate(Settings, direction, Plan);

    private static Drive Take(Drive drive, ForkSide side) => drive.Take(side)!.Value.Drive;

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void No_tower_stands_on_any_road_and_none_overlap(TravelDirection direction)
    {
        var drive = Take(Take(Start(direction), ForkSide.Near), ForkSide.Far);
        var towers = InteractiveFiction.Driving.Models.Skyline.Generate(drive, Skyline);

        Assert.NotEmpty(towers);
        AssertOffTheRoad(drive, towers);

        var sorted = towers.OrderBy(tower => tower.Footprint.Center.X).ToArray();
        for (var i = 0; i < sorted.Length; i++)
        for (var j = i + 1; j < sorted.Length && sorted[j].Footprint.Center.X - sorted[i].Footprint.Center.X < 2 * Skyline.MaxSide; j++)
            Assert.False(sorted[i].Footprint.Overlaps(sorted[j].Footprint), $"{sorted[i]} and {sorted[j]} overlap");
    }

    /// <summary>No tower stands within its clearance of any section of the road: no corner, and no stretch of spine across it.</summary>
    private static void AssertOffTheRoad(Drive drive, IEnumerable<Tower> towers)
    {
        foreach (var tower in towers)
        foreach (var section in drive.Network.Sections.Values)
        {
            var reach = section.Reach(drive.Layout) + Skyline.Clearance - 0.5f;
            var spine = section.Frame.Spine;
            foreach (var corner in tower.Footprint.Corners)
            {
                var point = spine.Project(corner);
                if (point.Distance > 1 && point.Distance < section.Length - 1)
                    Assert.True(MathF.Abs(point.Offset) >= reach,
                        $"{tower} of section {tower.Section} stands on section {section.Id} ({section.Role})");
            }

            var footprint = tower.Footprint;
            foreach (var at in spine.Points)
            {
                var local = at - footprint.Center;
                Assert.False(MathF.Abs(Vector2.Dot(local, footprint.Along)) <= footprint.HalfExtents.X
                             && MathF.Abs(Vector2.Dot(local, footprint.Across)) <= footprint.HalfExtents.Y,
                    $"{tower} of section {tower.Section} stands across section {section.Id} ({section.Role})");
            }
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right, 1f)]
    [InlineData(TravelDirection.Right, 0f)]
    [InlineData(TravelDirection.Left, 1f)]
    [InlineData(TravelDirection.Left, 0f)]
    public void Towers_never_stand_on_the_road_as_it_is_built_on(TravelDirection direction, float mergeChance)
    {
        // As SkylineNode lines it: the drive as prepared, then the road built on after every fork.
        var settings = Settings with { Junction = new JunctionSettings { MergeChance = mergeChance } };
        var drive = Drive.Generate(settings, direction, Plan);
        var towers = InteractiveFiction.Driving.Models.Skyline.Extend([], drive.Network, drive.Settings, Skyline, drive.Start.Section);
        AssertOffTheRoad(drive, towers);

        foreach (var side in new[] { ForkSide.Near, ForkSide.Near, ForkSide.Far, ForkSide.Near })
        {
            if (drive.Take(side) is not { } taken)
                break;
            drive = taken.Drive;
            towers = InteractiveFiction.Driving.Models.Skyline.Extend(towers, drive.Network, drive.Settings, Skyline, drive.Start.Section);
            AssertOffTheRoad(drive, towers);
        }
    }

    [Fact]
    public void Towers_already_standing_stay_as_the_road_is_built_on_and_go_with_the_road_dropped()
    {
        var drive = Start();
        var before = InteractiveFiction.Driving.Models.Skyline.Generate(drive, Skyline);
        var taken = Take(drive, ForkSide.Far);

        var after = InteractiveFiction.Driving.Models.Skyline.Extend(before, taken.Network, taken.Settings, Skyline, taken.Start.Section);

        Assert.True(after.Count > before.Count);
        Assert.All(before, tower => Assert.Contains(tower, after));
        Assert.All(after.Where(tower => !before.Contains(tower)),
            tower => Assert.False(drive.Network.Sections.ContainsKey(tower.Section), "new towers line the new road"));

        var pruned = taken.Prune(taken.Network.OpenFork!.Path, 100);
        var kept = InteractiveFiction.Driving.Models.Skyline.Extend(after, pruned.Network, pruned.Settings, Skyline, pruned.Start.Section);
        Assert.All(kept, tower => Assert.True(pruned.Network.Sections.ContainsKey(tower.Section)));
    }

    [Fact]
    public void Gantries_span_only_the_full_width_road_clear_of_lanes_still_opening()
    {
        var settings = Settings with { Junction = new JunctionSettings { MergeChance = 0 } };
        var drive = Drive.Generate(settings, TravelDirection.Right, Plan).Take(ForkSide.Far)!.Value.Drive;
        var config = new GantrySettings { Spacing = 120, SpacingJitter = 0.1f };

        var gantries = GantryLayout.Place(drive, config);

        Assert.Contains(gantries, gantry => gantry.Section != drive.Start.Section);
        foreach (var gantry in gantries)
        {
            var section = drive.Network.Sections[gantry.Section];
            Assert.Equal(SectionRole.Trunk, section.Role);
            Assert.Equal(section.Frame.Spine.PositionAt(gantry.Distance), gantry.Position);
            var opening = Enumerable.Range(0, section.Lanes).Max(section.LaneStart);
            if (opening > 0)
                Assert.True(section.Frame.T(gantry.Distance) >= opening, "no gantry where lanes are still opening");
        }
    }

    [Fact]
    public void Gantries_already_standing_stay_where_they_stood_as_the_road_is_built_on()
    {
        var drive = Start();
        var before = GantryLayout.Place(drive, new GantrySettings());

        var after = GantryLayout.Place(Take(drive, ForkSide.Far), new GantrySettings());

        foreach (var gantry in before)
            Assert.Contains(after, other => other.Section == gantry.Section && other.Distance == gantry.Distance && other.Seed == gantry.Seed);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Before_a_split_the_camera_keeps_between_both_branches(TravelDirection direction)
    {
        var drive = Start(direction);
        var fork = drive.Network.OpenFork!;
        var parent = drive.Network.Sections[fork.Parent];
        var near = drive.Network.Sections[fork.Near.Section];
        var far = drive.Network.Sections[fork.Far.Section];
        var bike = drive.Network.At(parent.Id, parent.Length - 20, 0);

        var target = CameraFraming.RoadTarget(drive.Network, bike, 120, Release);

        var here = parent.Frame.PointAt(parent.Length - 20, 0).Y;
        var middle = (near.Frame.PointAt(100, 0).Y + far.Frame.PointAt(100, 0).Y) / 2;
        Assert.Equal((here + middle) / 2, target, 1f);
        Assert.InRange(target, MathF.Min(near.Frame.PointAt(100, 0).Y, far.Frame.PointAt(100, 0).Y), MathF.Max(near.Frame.PointAt(100, 0).Y, far.Frame.PointAt(100, 0).Y));
    }

    private const float Release = 40;
    private const float Lead = 20;

    /// <summary>Where the camera wants the road with the bike <paramref name="t"/> into the branch on <paramref name="side"/>.</summary>
    private static float BranchTarget(Drive drive, ForkSide side, float t) =>
        CameraFraming.RoadTarget(drive.Network, drive.Network.At(drive.Network.OpenFork!.Branch(side).Section, t, 0), Lead, Release);

    /// <summary>Where the camera would want the road on the branch on <paramref name="side"/> alone.</summary>
    private static float OwnTarget(Drive drive, ForkSide side, float t)
    {
        var section = drive.Network.Sections[drive.Network.OpenFork!.Branch(side).Section];
        return (section.Frame.PointAt(t, 0).Y + section.Frame.PointAt(t + Lead, 0).Y) / 2;
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Until_the_nose_the_camera_keeps_between_both_branches_whichever_lanes_the_bike_is_in(TravelDirection direction)
    {
        var drive = Start(direction);
        var fork = drive.Network.OpenFork!;
        var nose = MathF.Min(fork.Near.Nose, fork.Far.Nose);

        foreach (var t in new[] { 1f, nose / 2, nose - 1 })
        {
            var onNear = BranchTarget(drive, ForkSide.Near, t);
            var onFar = BranchTarget(drive, ForkSide.Far, t);
            Assert.Equal(onNear, onFar, 0.01f);
            Assert.Equal((OwnTarget(drive, ForkSide.Near, t) + OwnTarget(drive, ForkSide.Far, t)) / 2, onNear, 0.01f);
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right, ForkSide.Near)]
    [InlineData(TravelDirection.Right, ForkSide.Far)]
    [InlineData(TravelDirection.Left, ForkSide.Near)]
    [InlineData(TravelDirection.Left, ForkSide.Far)]
    public void Past_the_nose_the_camera_eases_onto_the_branch_taken_without_a_jump(TravelDirection direction, ForkSide side)
    {
        var drive = Start(direction);
        var nose = drive.Network.OpenFork!.Branch(side).Nose;
        var other = side.Other();

        // At the nose it is still between both, and it gets there without a step.
        Assert.Equal(BranchTarget(drive, side, nose - 0.01f), BranchTarget(drive, side, nose + 0.01f), 0.01f);
        Assert.Equal((OwnTarget(drive, side, nose) + OwnTarget(drive, other, nose)) / 2, BranchTarget(drive, side, nose), 0.01f);

        // Once the release has run, it follows the branch taken alone.
        Assert.Equal(OwnTarget(drive, side, nose + Release), BranchTarget(drive, side, nose + Release), 0.01f);
        Assert.Equal(OwnTarget(drive, side, nose + Release + 30), BranchTarget(drive, side, nose + Release + 30), 0.01f);

        // In between it moves steadily from the middle onto the branch: a share that only grows.
        var last = 0f;
        for (var t = nose; t <= nose + Release; t += 1)
        {
            var mine = OwnTarget(drive, side, t);
            var theirs = OwnTarget(drive, other, t);
            var share = (BranchTarget(drive, side, t) - theirs) / (mine - theirs);
            Assert.InRange(share, last - 1e-3f, 1 + 1e-3f);
            last = share;
        }

        Assert.Equal(1, last, 0.01f);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 0.5f)]
    [InlineData(TravelDirection.Left, 0.5f)]
    [InlineData(TravelDirection.Right, 0f)]
    [InlineData(TravelDirection.Right, 1f)]
    public void Lining_the_start_first_and_the_first_split_after_stands_the_same_towers_as_lining_both_at_once(
        TravelDirection direction, float mergeChance)
    {
        var settings = Settings with { Junction = Settings.Junction with { MergeChance = mergeChance } };
        var drive = Drive.Generate(settings, direction, Plan);
        var opening = drive.Opening();

        var atOnce = InteractiveFiction.Driving.Models.Skyline.Generate(drive, Skyline);
        var first = InteractiveFiction.Driving.Models.Skyline.Generate(opening, Skyline);
        var after = InteractiveFiction.Driving.Models.Skyline.Extend(first, drive.Network, drive.Settings, Skyline, drive.Start.Section);

        Assert.Equal(Describe(atOnce), Describe(after));
        // The start is not lined as the end of the road: the city past it waits for the split.
        Assert.True(first.Count < atOnce.Count);
    }

    private static List<string> Describe(IEnumerable<Tower> towers) =>
        towers.Select(tower => $"{tower.Section}:{tower.Footprint.Center.X:F3},{tower.Footprint.Center.Y:F3}:{tower.Bottom:F2}-{tower.Top:F2}")
            .Order().ToList();
}
