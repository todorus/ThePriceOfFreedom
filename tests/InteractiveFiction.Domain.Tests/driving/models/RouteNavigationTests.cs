using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class RouteNavigationTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default;

    private const NavIcon Correct = NavIcon.CorrectLane;
    private const NavIcon Wrong = NavIcon.WrongLane;

    private static Drive Planned(params PlannedSplit[] splits) =>
        Drive.Generate(Settings, TravelDirection.Right, RoutePlan.Create(5000, 1000, Settings.Junction.MinGap, splits));

    [Fact]
    public void From_the_start_it_shows_how_far_the_first_split_is()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Far), new PlannedSplit(3500, ForkSide.Near));

        Assert.Equal(1500, RouteNavigation.Next(drive, 0).Distance!.Value, 0.01f);
        Assert.Equal(1100, RouteNavigation.Next(drive, 400).Distance!.Value, 0.01f);
    }

    [Theory]
    [InlineData(ForkSide.Far, new[] { Correct, Correct, Wrong, Wrong })]
    [InlineData(ForkSide.Near, new[] { Wrong, Wrong, Correct, Correct })]
    public void Before_a_split_it_shows_every_lane_top_to_bottom_with_the_correct_forks_lanes_marked(ForkSide correct, NavIcon[] expected)
    {
        var drive = Planned(new PlannedSplit(1500, correct));

        Assert.Equal(expected, RouteNavigation.Next(drive, 0).Icons);
    }

    [Fact]
    public void It_shows_the_first_split_before_the_road_through_it_is_built()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));
        var opening = drive.Opening();

        Assert.Null(opening.Network.OpenFork);
        Assert.Equal(RouteNavigation.Next(drive, 200), RouteNavigation.Next(opening, 200), new ReadoutComparer());
    }

    [Fact]
    public void Past_where_the_road_splits_it_shows_the_split_without_a_distance_until_a_fork_is_taken()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));

        var readout = RouteNavigation.Next(drive, 1600);

        Assert.Null(readout.Distance);
        Assert.Equal([Wrong, Wrong, Correct, Correct], readout.Icons);
    }

    [Fact]
    public void At_the_split_itself_it_shows_no_distance()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));

        Assert.Null(RouteNavigation.Next(drive, 1500).Distance);
        Assert.Equal(1, RouteNavigation.Next(drive, 1499).Distance!.Value, 0.01f);
    }

    [Theory]
    [InlineData(ForkSide.Near)]
    [InlineData(ForkSide.Far)]
    public void Down_the_leg_of_the_fork_taken_it_still_shows_that_split_without_a_distance(ForkSide taken)
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near), new PlannedSplit(3500, ForkSide.Far));
        var (after, _) = drive.Take(taken)!.Value;
        var leg = RouteNavigation.LastLeg(after)!.Value;

        var readout = RouteNavigation.Next(after, leg.End - 1);

        Assert.Null(readout.Distance);
        Assert.Equal([Wrong, Wrong, Correct, Correct], readout.Icons);
    }

    [Fact]
    public void The_leg_of_a_fork_ends_where_its_branch_ends()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));
        var fork = drive.Network.OpenFork!;
        var (after, _) = drive.Take(ForkSide.Far)!.Value;

        var leg = RouteNavigation.LastLeg(after)!.Value;

        Assert.Equal(fork.Id, leg.Fork.Id);
        Assert.True(leg.Wrong);
        Assert.Equal(after.Network.Sections[fork.Far.Section].PathEnd, leg.End, 0.01f);
        Assert.True(leg.End > fork.Path + fork.Far.Nose);
        Assert.Null(RouteNavigation.LastLeg(drive));
    }

    [Fact]
    public void Out_of_the_leg_of_the_correct_fork_it_shows_the_next_split()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near), new PlannedSplit(3500, ForkSide.Far));
        var (after, _) = drive.Take(ForkSide.Near)!.Value;
        var end = RouteNavigation.LastLeg(after)!.Value.End;

        var readout = RouteNavigation.Next(after, end);

        // The next split is 2000 m of full-width road on from where the junction ends.
        Assert.Equal(after.Progress.JunctionEnd + 2000 - end, readout.Distance!.Value, 0.01f);
        Assert.Equal([Correct, Correct, Wrong, Wrong], readout.Icons);
    }

    [Fact]
    public void Out_of_the_leg_of_a_wrong_fork_it_shows_the_detours_own_split_a_detour_on()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));
        var (detour, _) = drive.Take(ForkSide.Far)!.Value;
        var end = RouteNavigation.LastLeg(detour)!.Value.End;

        var readout = RouteNavigation.Next(detour, end + 10);

        // The detour's own split is a detour of full-width road on from where the junction ends.
        Assert.Equal(detour.Progress.JunctionEnd + 1000 - end - 10, readout.Distance!.Value, 0.01f);
        Assert.Equal([Wrong, Wrong, Correct, Correct], readout.Icons);
    }

    [Fact]
    public void With_the_last_split_behind_it_shows_the_finish_and_the_distance_left()
    {
        var drive = Planned(new PlannedSplit(1500, ForkSide.Near));

        var (taken, _) = drive.Take(ForkSide.Near)!.Value;
        var path = RouteNavigation.LastLeg(taken)!.Value.End + 10;

        var readout = RouteNavigation.Next(taken, path);
        Assert.Equal([NavIcon.Finish], readout.Icons);
        Assert.Equal(taken.Remaining(path), readout.Distance!.Value, 0.01f);
        // The junction is no distance: 3500 m of full-width road are left from where it ends.
        Assert.Equal(3500 - (path - taken.Progress.JunctionEnd), readout.Distance!.Value, 0.01f);
    }

    [Fact]
    public void A_drive_that_never_splits_shows_the_finish_from_the_start()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 2000, forks: 0, seed: 1);

        var readout = RouteNavigation.Next(drive, 0);

        Assert.Equal([NavIcon.Finish], readout.Icons);
        Assert.Equal(2000, readout.Distance!.Value, 0.01f);
    }

    [Fact]
    public void A_highway_with_an_odd_number_of_lanes_never_splits_so_shows_the_finish()
    {
        var settings = Settings with { Layout = Settings.Layout with { LaneCount = 3 } };
        var drive = Drive.Generate(settings, TravelDirection.Right, 4000, forks: 2, seed: 1);

        Assert.Equal([NavIcon.Finish], RouteNavigation.Next(drive, 0).Icons);
    }

    [Fact]
    public void The_distance_never_goes_below_zero_at_the_target()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 2000, forks: 0, seed: 1);

        Assert.Equal(0f, RouteNavigation.Next(drive, 2300).Distance);
    }

    private sealed class ReadoutComparer : IEqualityComparer<NavReadout>
    {
        public bool Equals(NavReadout? x, NavReadout? y) =>
            x is not null && y is not null && Equals(x.Distance, y.Distance) && x.Icons.SequenceEqual(y.Icons);

        public int GetHashCode(NavReadout obj) => obj.Distance.GetHashCode();
    }
}
