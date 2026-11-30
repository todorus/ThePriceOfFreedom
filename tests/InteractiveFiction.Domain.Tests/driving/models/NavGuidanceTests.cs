using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class NavGuidanceTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default;
    private static readonly NavGuidance Guidance = new(3f, 1000f);

    private static Drive Planned(params PlannedSplit[] splits) =>
        Drive.Generate(Settings, TravelDirection.Right, RoutePlan.Create(6000, 1000, Settings.Junction.MinGap, splits));

    /// <summary>A drive whose first split the bike took the wrong way, and where the leg of that fork ends.</summary>
    private static (Drive Drive, float End) Detour()
    {
        var (detour, _) = Planned(new PlannedSplit(1500, ForkSide.Near)).Take(ForkSide.Far)!.Value;
        return (detour, RouteNavigation.LastLeg(detour)!.Value.End);
    }

    [Fact]
    public void Down_the_leg_of_a_wrong_fork_it_does_not_reroute_yet()
    {
        var (detour, end) = Detour();

        var guidance = Guidance.Advance(detour, end - 1, 0.5f);

        Assert.False(guidance.Rerouting);
        Assert.Null(guidance.Readout(detour, end - 1).Distance);
    }

    [Fact]
    public void Coming_out_of_the_leg_of_a_wrong_fork_it_reroutes_and_shows_nothing_else()
    {
        var (detour, end) = Detour();

        var guidance = Guidance.Advance(detour, end - 1, 0).Advance(detour, end + 1, 0.016f);

        Assert.True(guidance.Rerouting);
        Assert.Equal(end, guidance.Active!.From, 0.01f);
        var readout = guidance.Readout(detour, end + 1);
        Assert.True(readout.Rerouting);
        Assert.Empty(readout.Icons);
        Assert.Null(readout.Distance);
    }

    [Fact]
    public void Coming_out_of_the_leg_of_the_correct_fork_it_never_reroutes()
    {
        var (taken, _) = Planned(new PlannedSplit(1500, ForkSide.Near), new PlannedSplit(3500, ForkSide.Far)).Take(ForkSide.Near)!.Value;
        var end = RouteNavigation.LastLeg(taken)!.Value.End;

        var guidance = Guidance.Advance(taken, end + 1, 0.016f);

        Assert.False(guidance.Rerouting);
        Assert.False(guidance.Readout(taken, end + 1).Rerouting);
    }

    [Fact]
    public void The_reroute_ends_after_its_time()
    {
        var (detour, end) = Detour();
        var guidance = Guidance.Advance(detour, end, 0);

        guidance = guidance.Advance(detour, end + 10, 2.9f);
        Assert.True(guidance.Rerouting);

        guidance = guidance.Advance(detour, end + 11, 0.1f);
        Assert.False(guidance.Rerouting);
        var readout = guidance.Readout(detour, end + 11);
        Assert.False(readout.Rerouting);
        Assert.Equal(detour.Progress.NextForkAt!.Value - end - 11, readout.Distance!.Value, 0.01f);
    }

    [Fact]
    public void The_reroute_ends_after_its_distance()
    {
        var (detour, end) = Detour();
        var guidance = new NavGuidance(3f, 100f).Advance(detour, end, 0);

        guidance = guidance.Advance(detour, end + 99, 0.1f);
        Assert.True(guidance.Rerouting);

        guidance = guidance.Advance(detour, end + 100, 0.1f);
        Assert.False(guidance.Rerouting);
    }

    [Fact]
    public void The_reroute_ends_at_whichever_limit_comes_first()
    {
        var (detour, end) = Detour();
        var fast = new NavGuidance(3f, 100f).Advance(detour, end, 0).Advance(detour, end + 150, 0.5f);
        var slow = new NavGuidance(3f, 100f).Advance(detour, end, 0).Advance(detour, end + 20, 3.5f);

        Assert.False(fast.Rerouting);
        Assert.False(slow.Rerouting);
    }

    [Fact]
    public void The_reroute_never_runs_past_the_next_split()
    {
        var (detour, end) = Detour();
        var forkAt = detour.Progress.NextForkAt!.Value;
        var guidance = new NavGuidance(100f, 5000f).Advance(detour, end, 0);

        guidance = guidance.Advance(detour, forkAt - 1, 1f);
        Assert.True(guidance.Rerouting);

        guidance = guidance.Advance(detour, forkAt, 1f);
        Assert.False(guidance.Rerouting);
    }

    [Fact]
    public void Each_wrong_fork_reroutes_once()
    {
        var (detour, end) = Detour();
        var guidance = Guidance.Advance(detour, end, 0).Advance(detour, end + 10, 5f);
        Assert.False(guidance.Rerouting);

        guidance = guidance.Advance(detour, end + 20, 0.1f);

        Assert.False(guidance.Rerouting);
    }

    [Fact]
    public void A_second_wrong_fork_in_a_row_reroutes_again()
    {
        var (detour, end) = Detour();
        var guidance = Guidance.Advance(detour, end, 0).Advance(detour, end + 10, 5f);
        var first = detour.Network.Forks.Values.Single(fork => fork.Taken is not null).Id;

        var (deeper, taken) = detour.Take(detour.Network.OpenFork!.Correct.Other())!.Value;
        var leg = RouteNavigation.LastLeg(deeper)!.Value;
        guidance = guidance.Advance(deeper, leg.End - 1, 0.1f);
        Assert.False(guidance.Rerouting);
        guidance = guidance.Advance(deeper, leg.End, 0.1f);

        Assert.Equal(1, taken.DetourDepth);
        Assert.NotEqual(first, leg.Fork.Id);
        Assert.True(guidance.Rerouting);
        Assert.Equal(leg.Fork.Id, guidance.Active!.ForkId);
    }

    [Fact]
    public void A_fork_taken_while_rerouting_ends_the_reroute()
    {
        var (detour, end) = Detour();
        var guidance = new NavGuidance(100f, 5000f).Advance(detour, end, 0);

        var (back, _) = detour.Take(detour.Network.OpenFork!.Correct)!.Value;
        guidance = guidance.Advance(back, detour.Progress.NextForkAt!.Value - 1, 0.1f);

        Assert.False(guidance.Rerouting);
    }
}
