using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class LineWatchTests
{
    private static readonly HighwayLayout Layout = new() { LaneCount = 4, LaneWidth = 3.6f };
    private static readonly TrafficSettings Settings = new() { Seed = 3 };
    private const float Margin = 0.6f;

    [Theory]
    [InlineData(-3.6f, 0)]
    [InlineData(-3.2f, 0)]
    [InlineData(0f, 1)]
    [InlineData(0.55f, 1)]
    [InlineData(-0.55f, 1)]
    [InlineData(3.6f, 2)]
    public void The_bike_rides_the_line_it_is_close_to(float offset, int line)
    {
        Assert.Equal(line, LineWatch.LineAt(Layout, offset, Margin));
    }

    [Theory]
    [InlineData(-1.8f)] // the middle of lane 1
    [InlineData(1f)]
    [InlineData(5.4f)] // the middle of the far lane
    [InlineData(7.2f)] // the road's far edge
    [InlineData(-7.2f)] // the road's near edge
    public void Away_from_the_lines_between_lanes_the_bike_rides_none(float offset)
    {
        Assert.Null(LineWatch.LineAt(Layout, offset, Margin));
    }

    [Fact]
    public void The_timer_runs_while_the_bike_stays_on_its_line()
    {
        var watch = LineWatch.Step(LineWatch.None, 1, Settings, 0.5);
        watch = LineWatch.Step(watch, 1, Settings, 0.5);
        watch = LineWatch.Step(watch, 1, Settings, 0.25);

        Assert.Equal(1, watch.Line);
        Assert.Equal(0.75, watch.Riding, 1e-9);
    }

    [Fact]
    public void Leaving_the_line_or_moving_to_another_starts_the_timer_over()
    {
        var riding = LineWatch.Step(LineWatch.Step(LineWatch.None, 1, Settings, 0), 1, Settings, 2);

        var left = LineWatch.Step(riding, null, Settings, 0.1);
        Assert.Null(left.Line);
        Assert.Equal(0, left.Riding);

        var moved = LineWatch.Step(riding, 2, Settings, 0.1);
        Assert.Equal(2, moved.Line);
        Assert.Equal(0, moved.Riding);
        Assert.NotEqual(riding.Episode, moved.Episode);

        var back = LineWatch.Step(left, 1, Settings, 0.1);
        Assert.Equal(0, back.Riding);
        Assert.NotEqual(riding.Episode, back.Episode);
    }

    [Fact]
    public void Every_stretch_on_a_line_waits_its_own_delay_between_the_least_and_the_most()
    {
        var watch = LineWatch.Step(LineWatch.None, 1, Settings, 0);
        var delays = new List<double>();
        for (var i = 0; i < 200; i++)
        {
            delays.Add(watch.Delay);
            watch = watch.Sprung(Settings);
        }

        Assert.All(delays, delay => Assert.InRange(delay, Settings.TrapDelayMin, Settings.TrapDelayMax));
        Assert.True(delays.Distinct().Count() > 100);
        Assert.True(delays.Min() < Settings.TrapDelayMin + 0.2 && delays.Max() > Settings.TrapDelayMax - 0.2);
    }

    [Fact]
    public void The_same_seed_gives_the_same_delays()
    {
        var once = LineWatch.Step(LineWatch.None, 1, Settings, 0).Sprung(Settings);
        var again = LineWatch.Step(LineWatch.None, 1, Settings, 0).Sprung(Settings);
        var other = LineWatch.Step(LineWatch.None, 1, Settings with { Seed = 4 }, 0).Sprung(Settings with { Seed = 4 });

        Assert.Equal(once, again);
        Assert.NotEqual(once.Delay, other.Delay);
    }

    [Fact]
    public void A_trap_is_armed_once_the_bike_has_ridden_its_line_for_the_delay()
    {
        var watch = LineWatch.Step(LineWatch.None, 1, Settings, 0);
        var riding = 0.0;
        while (riding + 0.1 < watch.Delay)
        {
            watch = LineWatch.Step(watch, 1, Settings, 0.1);
            riding += 0.1;
            Assert.False(watch.IsArmed);
        }

        watch = LineWatch.Step(watch, 1, Settings, 0.2);
        Assert.True(watch.IsArmed);

        var sprung = watch.Sprung(Settings);
        Assert.False(sprung.IsArmed);
        Assert.Equal(1, sprung.Line);
        Assert.Equal(0, sprung.Riding);
    }
}
