using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class RaceTests
{
    private static readonly Race Minute = new(new Countdown(TimeSpan.FromSeconds(60)));
    private static readonly Race Unlimited = new(new Countdown(null));

    [Fact]
    public void A_new_race_is_driving()
    {
        Assert.Equal(RaceState.Driving, Minute.State);
        Assert.True(Minute.Driving);
        Assert.False(Minute.Clock.Stopped);
    }

    [Fact]
    public void Ticking_within_the_limit_keeps_driving_and_moves_the_clock_on()
    {
        var race = Minute.Tick(30);

        Assert.Equal(RaceState.Driving, race.State);
        Assert.Equal(TimeSpan.FromSeconds(30), race.Clock.Elapsed);
    }

    [Fact]
    public void The_time_running_out_fails_the_race_and_stops_the_clock()
    {
        var race = Minute.Tick(59).Tick(2);

        Assert.Equal(RaceState.Failed, race.State);
        Assert.False(race.Driving);
        Assert.True(race.Clock.Stopped);
        Assert.True(race.Clock.Expired);
    }

    [Fact]
    public void Reaching_the_limit_exactly_is_too_late()
    {
        Assert.Equal(RaceState.Failed, Minute.Tick(60).State);
    }

    [Fact]
    public void Arriving_in_time_completes_the_race_and_stops_the_clock()
    {
        var race = Minute.Tick(30).Arrive();

        Assert.Equal(RaceState.Completed, race.State);
        Assert.True(race.Clock.Stopped);
        Assert.True(race.Clock.DeadlineMet);
        Assert.Equal(TimeSpan.FromSeconds(30), race.Clock.Elapsed);
    }

    [Fact]
    public void Arriving_after_the_race_failed_changes_nothing()
    {
        var failed = Minute.Tick(61);

        Assert.Same(failed, failed.Arrive());
    }

    [Fact]
    public void Time_running_out_after_the_race_was_completed_changes_nothing()
    {
        var completed = Minute.Tick(59).Arrive();

        Assert.Same(completed, completed.Tick(10));
        Assert.Equal(RaceState.Completed, completed.Tick(10).State);
    }

    [Fact]
    public void A_completed_race_stays_completed_when_the_bike_arrives_again()
    {
        var completed = Minute.Arrive();

        Assert.Same(completed, completed.Arrive());
    }

    [Fact]
    public void A_failed_race_takes_no_more_time()
    {
        var failed = Minute.Tick(61);

        Assert.Same(failed, failed.Tick(1));
    }

    [Fact]
    public void Without_a_limit_the_race_never_fails()
    {
        var race = Unlimited.Tick(1_000_000);

        Assert.Equal(RaceState.Driving, race.State);
        Assert.Equal(RaceState.Completed, race.Arrive().State);
    }
}
