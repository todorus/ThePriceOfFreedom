using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class RouteProgressTests
{
    private static readonly RoutePlan Plan = RoutePlan.Create(4000, 1000, 300,
        [new(1000, ForkSide.Far), new(2500, ForkSide.Near)]);

    [Fact]
    public void On_the_main_route_the_target_is_the_routes_length_away()
    {
        var progress = RouteProgress.Start(Plan);

        Assert.Equal(4000, progress.Remaining(0));
        Assert.Equal(3000, progress.Remaining(1000));
        Assert.Equal(1000, progress.NextForkAt);
        Assert.False(progress.OnDetour);
    }

    [Fact]
    public void A_wrong_fork_adds_the_detour_to_the_route()
    {
        var (progress, fork) = RouteProgress.Start(Plan).Take(ForkSide.Near);

        Assert.Equal(new ForkTaken(0, 0, ForkSide.Near, false, 1000), fork);
        Assert.Equal(4000, progress.Remaining(1000));
        Assert.True(progress.OnDetour);
        Assert.Equal(1, progress.DetourDepth);
    }

    [Fact]
    public void The_detour_splits_again_a_detour_length_on_with_the_same_fork_correct()
    {
        var (progress, _) = RouteProgress.Start(Plan).Take(ForkSide.Near);

        Assert.Equal(2000, progress.NextForkAt);
        Assert.Equal(ForkSide.Far, progress.Upcoming?.Correct);
    }

    [Fact]
    public void Every_wrong_fork_in_a_row_adds_another_detour()
    {
        var progress = RouteProgress.Start(Plan);
        ForkTaken fork = default;
        for (var i = 0; i < 3; i++)
            (progress, fork) = progress.Take(ForkSide.Near);

        Assert.Equal(new ForkTaken(0, 2, ForkSide.Near, false, 1000), fork);
        Assert.Equal(3, progress.DetourDepth);
        Assert.Equal(7000, progress.Target);
        Assert.Equal(4000, progress.NextForkAt);
    }

    [Fact]
    public void Back_on_the_main_route_the_next_split_of_the_plan_comes_shifted_by_the_detours()
    {
        var (detour, _) = RouteProgress.Start(Plan).Take(ForkSide.Near);
        var (back, fork) = detour.Take(ForkSide.Far);

        Assert.Equal(new ForkTaken(0, 1, ForkSide.Far, true, 0), fork);
        Assert.False(back.OnDetour);
        Assert.Equal(1, back.NextSplit);
        Assert.Equal(3500, back.NextForkAt);
        Assert.Equal(5000, back.Target);
    }

    [Fact]
    public void The_correct_fork_adds_nothing()
    {
        var (progress, fork) = RouteProgress.Start(Plan).Take(ForkSide.Far);

        Assert.True(fork.Correct);
        Assert.Equal(4000, progress.Target);
        Assert.Equal(2500, progress.NextForkAt);
    }

    [Fact]
    public void Once_every_split_is_behind_there_is_none_to_take()
    {
        var progress = RouteProgress.Start(Plan).Take(ForkSide.Far).Progress.Take(ForkSide.Near).Progress;

        Assert.Null(progress.Upcoming);
        Assert.Null(progress.NextForkAt);
        Assert.Throws<InvalidOperationException>(() => progress.Take(ForkSide.Near));
    }

    [Fact]
    public void The_remaining_distance_is_zero_at_and_past_the_target()
    {
        var (first, _) = RouteProgress.Start(Plan).Take(ForkSide.Far);
        var (progress, _) = first.Take(ForkSide.Near);

        Assert.False(progress.Arrived(3999));
        Assert.True(progress.Arrived(4000));
        Assert.Equal(0, progress.Remaining(4200));
    }

    [Fact]
    public void A_junction_pushes_the_next_split_and_the_target_back_by_its_length()
    {
        var (progress, _) = RouteProgress.Start(Plan).Take(ForkSide.Far, 400);

        Assert.Equal(400, progress.Junctions);
        Assert.Equal(1400, progress.JunctionEnd);
        Assert.Equal(2900, progress.NextForkAt);
        Assert.Equal(4400, progress.Target);
    }

    [Fact]
    public void The_distance_left_holds_through_a_junction()
    {
        var start = RouteProgress.Start(Plan);
        var (through, _) = start.Take(ForkSide.Far, 400);

        // Before the fork is taken, riding into the branch costs nothing.
        Assert.Equal(3000, start.Remaining(1000));
        Assert.Equal(3000, start.Remaining(1080));
        // Once it is taken, nothing until the branch is full width again.
        Assert.Equal(3000, through.Remaining(1080));
        Assert.Equal(3000, through.Remaining(1400));
        Assert.Equal(2900, through.Remaining(1500));
    }

    [Fact]
    public void A_wrong_fork_adds_its_junction_as_well_as_the_detour()
    {
        var (progress, fork) = RouteProgress.Start(Plan).Take(ForkSide.Near, 350);

        Assert.Equal(1000, fork.AddedDistance);
        Assert.Equal(1000 + 350 + 1000, progress.NextForkAt);
        Assert.Equal(4000 + 350 + 1000, progress.Target);
        Assert.Equal(4000, progress.Remaining(1350));
    }

    [Fact]
    public void A_bike_put_at_the_target_has_arrived_even_with_splits_ahead()
    {
        // As when a drive is skipped: the bike is taken to be at the target without riding through the splits.
        var progress = RouteProgress.Start(Plan);

        Assert.True(progress.Arrived(progress.Target));
        Assert.Equal(0, progress.Remaining(progress.Target));
        Assert.False(progress.Arrived(progress.Target - 1));
    }
}
