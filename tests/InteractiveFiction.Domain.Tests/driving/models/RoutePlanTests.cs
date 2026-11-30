using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class RoutePlanTests
{
    [Fact]
    public void Splits_are_kept_in_order_and_ones_without_room_around_them_are_left_out()
    {
        var plan = RoutePlan.Create(4000, 1000, 300,
        [
            new(2500, ForkSide.Near),
            new(1000, ForkSide.Far),
            new(1200, ForkSide.Near), // too close to the split before it
            new(100, ForkSide.Near), // too close to the start
            new(3800, ForkSide.Far), // too close to the target
            new(float.NaN, ForkSide.Far),
        ]);

        Assert.Equal([new PlannedSplit(1000, ForkSide.Far), new PlannedSplit(2500, ForkSide.Near)], plan.Splits);
        Assert.Equal(4000, plan.MainLength);
        Assert.Equal(1000, plan.DetourLength);
    }

    [Fact]
    public void A_detour_is_never_shorter_than_the_room_a_split_needs()
    {
        var plan = RoutePlan.Create(4000, 100, 300, [new(1000, ForkSide.Far)]);

        Assert.Equal(300, plan.DetourLength);
    }

    [Fact]
    public void A_straight_route_never_splits()
    {
        var plan = RoutePlan.Straight(3000);

        Assert.Empty(plan.Splits);
        Assert.Equal(3000, plan.MainLength);
    }

    [Theory]
    [InlineData(3000, 2)]
    [InlineData(3000, 1)]
    [InlineData(400, 7)]
    [InlineData(20000, 20)]
    public void Forks_divide_the_distance_into_equal_stretches_however_many_there_are(float distance, int forks)
    {
        var plan = RoutePlanner.Evenly(forks, distance, 1000, 3);

        Assert.Equal(forks, plan.Splits.Count);
        Assert.Equal(distance, plan.MainLength);
        var stretch = distance / (forks + 1);
        for (var i = 0; i < forks; i++)
            Assert.Equal(stretch * (i + 1), plan.Splits[i].MainDistance, 0.01f);
    }

    [Fact]
    public void The_default_drive_splits_at_one_and_two_kilometres()
    {
        var plan = RoutePlanner.Evenly(2, 3000, 1000, 1);

        Assert.Equal([1000f, 2000f], plan.Splits.Select(split => split.MainDistance));
        Assert.Equal(1000, plan.DetourLength);
    }

    [Fact]
    public void Where_the_forks_are_never_depends_on_the_seed_and_which_is_correct_does()
    {
        var plans = Enumerable.Range(0, 20).Select(seed => RoutePlanner.Evenly(4, 5000, 1000, seed)).ToArray();

        Assert.All(plans, plan => Assert.Equal(
            plans[0].Splits.Select(split => split.MainDistance), plan.Splits.Select(split => split.MainDistance)));
        Assert.True(plans.Select(plan => string.Concat(plan.Splits.Select(split => split.Correct))).Distinct().Count() > 1);
        Assert.Contains(plans.SelectMany(plan => plan.Splits), split => split.Correct == ForkSide.Near);
        Assert.Contains(plans.SelectMany(plan => plan.Splits), split => split.Correct == ForkSide.Far);
    }

    [Fact]
    public void The_same_seed_picks_the_same_correct_forks()
    {
        Assert.Equal(RoutePlanner.Evenly(5, 6000, 1000, 7).Splits, RoutePlanner.Evenly(5, 6000, 1000, 7).Splits);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void No_forks_is_a_straight_route(int forks)
    {
        var plan = RoutePlanner.Evenly(forks, 4000, 1000, 1);

        Assert.Empty(plan.Splits);
        Assert.Equal(4000, plan.MainLength);
    }
}
