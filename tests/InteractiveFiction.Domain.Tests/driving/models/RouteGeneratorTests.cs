using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class RouteGeneratorTests
{
    private static readonly RouteSettings Settings = RouteSettings.Default;
    private static readonly HighwayLayout Layout = Settings.Layout.Sanitized();

    private static readonly RoutePlan Plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap,
        [new(1000, ForkSide.Far), new(2500, ForkSide.Near)]);

    private static RouteNetwork Start(TravelDirection direction = TravelDirection.Right) =>
        RouteGenerator.Start(RouteProgress.Start(Plan), Settings, direction);

    private static (RouteNetwork Network, RouteProgress Progress) TakeOpen(RouteNetwork network, RouteProgress progress, ForkSide side)
    {
        var fork = network.OpenFork!;
        var (after, _) = progress.Take(side);
        return (RouteGenerator.Take(network, Settings, after, fork.Id, side), after);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_road_starts_behind_the_bike_and_splits_where_the_plan_says(TravelDirection direction)
    {
        var network = Start(direction);

        var first = network.First;
        Assert.Equal(-Settings.StartInset, first.PathStart);
        // The highway of a drive that never splits: from the origin towards screen right.
        Assert.True(first.Frame.Spine.PositionAt(0).Length() < 0.01f);
        Assert.Equal(direction.Sign(), MathF.Sign(first.Frame.Forward(0).X));
        var fork = Assert.Single(network.Forks.Values);
        Assert.Equal(1000, fork.Path, 0.5f);
        Assert.Equal(first.Id, fork.Parent);
        Assert.Equal(ForkSide.Far, fork.Correct);
        Assert.Null(fork.Taken);
    }

    [Fact]
    public void A_route_that_never_splits_is_one_highway_closed_at_both_ends()
    {
        var network = RouteGenerator.Start(RouteProgress.Start(RoutePlan.Straight(3000)), Settings, TravelDirection.Right);

        var section = Assert.Single(network.Sections.Values);
        Assert.Equal(Settings.StartInset + 3000 + Settings.RunOut, section.Length, 0.5f);
        Assert.Equal(2, network.Pieces.SelectMany(piece => piece.Elements).OfType<CapElement>().Count());
        Assert.Empty(network.Forks);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_near_lanes_split_off_towards_screen_down_and_the_far_lanes_towards_screen_up(TravelDirection direction)
    {
        var network = Start(direction);
        var fork = network.OpenFork!;
        var parent = network.Sections[fork.Parent];
        var near = network.Sections[fork.Near.Section];
        var far = network.Sections[fork.Far.Section];

        // At the split each branch is where its lanes were.
        Assert.True(Vector2.Distance(parent.Frame.PointAt(parent.Length, parent.LaneOffset(Layout, 0)),
            near.Frame.PointAt(0, near.LaneOffset(Layout, 0))) < 0.1f);
        Assert.True(Vector2.Distance(parent.Frame.PointAt(parent.Length, parent.LaneOffset(Layout, 3)),
            far.Frame.PointAt(0, far.LaneOffset(Layout, 1))) < 0.1f);

        // At their ends they are the spread apart, the near one screen down (+Z).
        var nearEnd = near.Frame.PointAt(near.Length, 0);
        var farEnd = far.Frame.PointAt(far.Length, 0);
        Assert.True(nearEnd.Y > farEnd.Y);
        Assert.True(Vector2.Distance(nearEnd, farEnd) > Settings.Junction.Spread);
    }

    [Theory]
    [InlineData(TravelDirection.Right, ForkSide.Far)]
    [InlineData(TravelDirection.Right, ForkSide.Near)]
    [InlineData(TravelDirection.Left, ForkSide.Far)]
    [InlineData(TravelDirection.Left, ForkSide.Near)]
    public void Every_lane_carries_on_where_it_ends_heading_the_same_way(TravelDirection direction, ForkSide first)
    {
        var progress = RouteProgress.Start(Plan);
        var network = RouteGenerator.Start(progress, Settings, direction);
        for (var i = 0; i < 3 && network.OpenFork is not null; i++)
            (network, progress) = TakeOpen(network, progress, i == 0 ? first : first.Other());

        Assert.NotEmpty(network.Links);
        foreach (var link in network.Links)
        {
            var from = network.Sections[link.FromSection];
            var to = network.Sections[link.ToSection];
            var end = from.Frame.PointAt(from.Length, from.LaneOffset(Layout, link.FromLane));
            var start = to.Frame.PointAt(0, to.LaneOffset(Layout, link.ToLane));
            Assert.True(Vector2.Distance(end, start) < 0.25f, $"{link}: {Vector2.Distance(end, start)} m apart");
            Assert.True(Vector2.Dot(from.Frame.Forward(from.Length), to.Frame.Forward(0)) > MathF.Cos(0.06f), $"{link} turns");
            Assert.Equal(from.PathEnd, to.PathStart, 0.5f);
        }
    }

    [Fact]
    public void Lanes_chain_into_single_tracks()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        (network, progress) = TakeOpen(network, progress, ForkSide.Near);
        (network, _) = TakeOpen(network, progress, ForkSide.Far);

        Assert.All(network.Links.GroupBy(link => (link.FromSection, link.FromLane)), group => Assert.Single(group));
        Assert.All(network.Links.GroupBy(link => (link.ToSection, link.ToLane)), group => Assert.Single(group));
    }

    [Fact]
    public void A_wrong_fork_splits_again_a_detour_on_and_the_right_one_at_the_plans_next_split()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();

        (network, progress) = TakeOpen(network, progress, ForkSide.Near);
        Assert.Equal(2000, network.OpenFork!.Path, 0.5f);
        Assert.Equal(1, network.OpenFork.DetourDepth);

        (network, progress) = TakeOpen(network, progress, ForkSide.Near);
        Assert.Equal(3000, network.OpenFork!.Path, 0.5f);

        (network, progress) = TakeOpen(network, progress, ForkSide.Far);
        Assert.Equal(4500, network.OpenFork!.Path, 0.5f);
        Assert.Equal(0, network.OpenFork.DetourDepth);
        Assert.Equal(1, network.OpenFork.SplitIndex);

        (network, progress) = TakeOpen(network, progress, ForkSide.Near);
        Assert.Null(network.OpenFork);
        var last = network.Sections.Values.Last(section => section.Role == SectionRole.Trunk);
        Assert.Equal(progress.Target + Settings.RunOut, last.PathEnd, 0.5f);
    }

    [Fact]
    public void On_a_detour_the_fork_back_to_the_main_route_merges_with_it()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        (network, _) = TakeOpen(network, progress, ForkSide.Near);

        var fork = network.OpenFork!;
        var back = fork.Branch(fork.Correct);
        Assert.Equal(JoinKind.Merge, back.Join);
        Assert.NotNull(back.Feeder);
        Assert.Equal(SectionRole.Feeder, network.Sections[back.Feeder!.Value].Role);
    }

    [Fact]
    public void The_road_merging_in_and_the_fork_not_taken_end_out_of_sight()
    {
        // As far as the camera sees up or down the screen, with room to spare.
        var camera = new CameraSettings().Sanitized();
        var sight = camera.Height / MathF.Tan(MathF.Atan2(camera.Height, camera.Back) - camera.FieldOfView * MathF.PI / 360) - camera.Back;
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        for (var i = 0; i < 4; i++)
        {
            var fork = network.OpenFork!;
            foreach (var side in new[] { ForkSide.Near, ForkSide.Far })
            {
                var branch = network.Sections[fork.Branch(side).Section];
                var other = network.Sections[fork.Branch(side.Other()).Section];
                var end = other.Frame.PointAt(other.Length, 0);
                var nearest = branch.Frame.Project(end);
                Assert.True(MathF.Abs(nearest.Offset) > sight + other.Reach(Layout), $"the other branch ends {nearest.Offset} m away");

                if (fork.Branch(side).Feeder is { } feeder)
                {
                    var road = network.Sections[feeder];
                    var start = branch.Frame.Project(road.Frame.PointAt(0, 0));
                    Assert.True(MathF.Abs(start.Offset) > sight + road.Reach(Layout), $"the merging road starts {start.Offset} m away");
                }
            }

            (network, progress) = TakeOpen(network, progress, i % 2 == 0 ? ForkSide.Near : ForkSide.Far);
            if (network.OpenFork is null)
                break;
        }
    }

    [Fact]
    public void The_fork_not_taken_is_closed_at_its_end()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        var fork = network.OpenFork!;
        var before = network.Pieces.Count(piece => piece.Owner == fork.Near.Section);

        (network, _) = TakeOpen(network, progress, ForkSide.Far);

        var caps = network.Pieces.Where(piece => piece.Owner == fork.Near.Section).Skip(before).ToList();
        Assert.Single(caps);
        Assert.IsType<CapElement>(Assert.Single(caps[0].Elements));
        Assert.Equal(ForkSide.Far, network.Forks[fork.Id].Taken);
    }

    [Fact]
    public void A_fork_already_taken_leaves_the_road_as_it_is()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        var fork = network.OpenFork!;
        var (after, _) = progress.Take(ForkSide.Far);
        var taken = RouteGenerator.Take(network, Settings, after, fork.Id, ForkSide.Far);

        Assert.Same(taken, RouteGenerator.Take(taken, Settings, after, fork.Id, ForkSide.Near));
    }

    [Fact]
    public void The_same_route_and_forks_give_the_same_road()
    {
        RouteNetwork Drive()
        {
            var progress = RouteProgress.Start(Plan);
            var network = Start();
            (network, progress) = TakeOpen(network, progress, ForkSide.Near);
            return TakeOpen(network, progress, ForkSide.Far).Network;
        }

        var a = Drive();
        var b = Drive();
        Assert.Equal(a.Sections.Keys, b.Sections.Keys);
        foreach (var id in a.Sections.Keys)
            Assert.Equal(a.Sections[id].Frame.Spine.Points, b.Sections[id].Frame.Spine.Points);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void A_point_on_the_road_is_found_on_its_section_with_its_path_distance(TravelDirection direction)
    {
        var network = Start(direction);
        var first = network.First;
        var fork = network.OpenFork!;
        var far = network.Sections[fork.Far.Section];
        var near = network.Sections[fork.Near.Section];

        var onTrunk = network.Locate(first.Frame.PointAt(500, 2));
        Assert.Equal(first.Id, onTrunk.Section);
        Assert.Equal(500 + first.PathStart, onTrunk.Path, 0.1f);
        Assert.Equal(2, onTrunk.Offset, 0.1f);

        var onFar = network.Locate(far.Frame.PointAt(100, 1), onTrunk);
        Assert.Equal(far.Id, onFar.Section);
        Assert.Equal(far.PathStart + 100, onFar.Path, 0.1f);

        var onNear = network.Locate(near.Frame.PointAt(5, -1));
        Assert.Equal(near.Id, onNear.Section);
    }

    [Theory]
    [InlineData(TravelDirection.Right, ForkSide.Far)]
    [InlineData(TravelDirection.Right, ForkSide.Near)]
    [InlineData(TravelDirection.Left, ForkSide.Far)]
    [InlineData(TravelDirection.Left, ForkSide.Near)]
    public void A_bike_that_changes_branch_before_the_nose_is_found_on_the_branch_it_changed_to(
        TravelDirection direction, ForkSide first)
    {
        var network = Start(direction);
        var fork = network.OpenFork!;
        var parent = network.Sections[fork.Parent];
        var from = network.Sections[fork.Branch(first).Section];
        var to = network.Sections[fork.Branch(first.Other()).Section];
        var onTrunk = network.Locate(parent.Frame.PointAt(parent.Length - 10, 0));

        var onFirst = network.Locate(from.Frame.PointAt(5, 0), onTrunk);
        Assert.Equal(from.Id, onFirst.Section);

        var t = fork.Branch(first.Other()).Nose * 0.8f;
        var changed = network.Locate(to.Frame.PointAt(t, 0), onFirst);
        Assert.Equal(to.Id, changed.Section);
        Assert.Equal(t, changed.T, 0.5f);
    }

    [Fact]
    public void Pruning_drops_the_road_well_behind_the_bike()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        (network, _) = TakeOpen(network, progress, ForkSide.Far);
        var first = network.First;

        var pruned = RouteGenerator.Prune(network, first.PathEnd + 400, 300);

        Assert.False(pruned.Sections.ContainsKey(first.Id));
        Assert.DoesNotContain(pruned.Pieces, piece => piece.Owner == first.Id);
        Assert.DoesNotContain(pruned.Links, link => link.FromSection == first.Id);
        Assert.True(pruned.Revision > network.Revision);
        Assert.Same(pruned, RouteGenerator.Prune(pruned, first.PathEnd + 400, 300));
    }

    [Fact]
    public void Every_change_to_the_road_is_a_new_revision()
    {
        var progress = RouteProgress.Start(Plan);
        var network = Start();
        Assert.Equal(1, network.Revision);

        (network, _) = TakeOpen(network, progress, ForkSide.Far);

        Assert.Equal(2, network.Revision);
    }

    [Fact]
    public void A_highway_with_an_odd_number_of_lanes_never_splits()
    {
        var settings = Settings with { Layout = Settings.Layout with { LaneCount = 3 } };

        var network = RouteGenerator.Start(RouteProgress.Start(Plan), settings, TravelDirection.Right);

        Assert.False(RouteGenerator.CanSplit(settings.Layout));
        Assert.Empty(network.Forks);
    }
}
