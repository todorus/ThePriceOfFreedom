using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class CountdownTests
{
    private static readonly Countdown Minute = new(TimeSpan.FromSeconds(60));

    private static Countdown Ticked(Countdown countdown, int steps, double step = 1.0 / 60)
    {
        for (var i = 0; i < steps; i++)
            countdown = countdown.Tick(step);
        return countdown;
    }

    [Fact]
    public void A_new_countdown_has_its_whole_limit_left()
    {
        Assert.Equal(TimeSpan.Zero, Minute.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(60), Minute.Remaining);
        Assert.False(Minute.Expired);
        Assert.True(Minute.DeadlineMet);
        Assert.False(Minute.Stopped);
    }

    [Fact]
    public void Each_tick_takes_its_step_off_the_time_left()
    {
        var countdown = Ticked(Minute, 60);

        Assert.Equal(1, countdown.ElapsedSeconds, 9);
        Assert.Equal(TimeSpan.FromSeconds(1), countdown.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(59), countdown.Remaining);
    }

    [Fact]
    public void A_long_drive_in_small_steps_does_not_fall_behind_the_clock()
    {
        var countdown = Ticked(new Countdown(TimeSpan.FromSeconds(1000)), 60_000);

        Assert.Equal(TimeSpan.FromSeconds(1000), countdown.Elapsed);
        Assert.Equal("0:00.000", CountdownReadout.Text(countdown.Remaining!.Value));
    }

    [Fact]
    public void Ticking_returns_a_new_countdown_and_leaves_the_old_one_as_it_was()
    {
        var ticked = Minute.Tick(1);

        Assert.Equal(TimeSpan.Zero, Minute.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(1), ticked.Elapsed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void A_step_that_is_not_a_positive_number_moves_it_nowhere(double step)
    {
        Assert.Same(Minute, Minute.Tick(step));
    }

    [Fact]
    public void A_huge_step_does_not_overflow()
    {
        var countdown = Minute.Tick(1e300);

        Assert.Equal(TimeSpan.MaxValue, countdown.Elapsed);
        Assert.True(countdown.Expired);
    }

    [Fact]
    public void Once_the_limit_has_passed_it_is_expired_with_nothing_left()
    {
        var countdown = Minute.Tick(59.5).Tick(1);

        Assert.True(countdown.Expired);
        Assert.False(countdown.DeadlineMet);
        Assert.Equal(TimeSpan.Zero, countdown.Remaining);
        Assert.Equal(60.5, countdown.Elapsed.TotalSeconds, 6);
    }

    [Fact]
    public void Reaching_the_limit_exactly_is_too_late()
    {
        var countdown = Minute.Tick(60);

        Assert.True(countdown.Expired);
        Assert.False(countdown.DeadlineMet);
    }

    [Fact]
    public void A_stopped_countdown_takes_no_more_time()
    {
        var stopped = Minute.Tick(10).Stop();

        Assert.True(stopped.Stopped);
        Assert.Same(stopped, stopped.Tick(100));
        Assert.Same(stopped, stopped.Stop());
        Assert.True(stopped.DeadlineMet);
        Assert.Equal(TimeSpan.FromSeconds(50), stopped.Remaining);
    }

    [Fact]
    public void Without_a_limit_it_counts_the_time_but_has_no_deadline()
    {
        var countdown = new Countdown(null).Tick(10_000);

        Assert.Equal(TimeSpan.FromSeconds(10_000), countdown.Elapsed);
        Assert.Null(countdown.Remaining);
        Assert.Null(countdown.Shown(0.5, 1.0 / 60));
        Assert.False(countdown.Expired);
        Assert.True(countdown.DeadlineMet);
    }

    [Fact]
    public void Between_steps_it_shows_the_time_left_less_the_part_of_the_step_under_way()
    {
        var countdown = Minute.Tick(10);

        Assert.Equal(TimeSpan.FromSeconds(50), countdown.Shown(0, 0.1));
        Assert.Equal(49.95, countdown.Shown(0.5, 0.1)!.Value.TotalSeconds, 6);
        Assert.Equal(49.9, countdown.Shown(1, 0.1)!.Value.TotalSeconds, 6);
    }

    [Fact]
    public void Between_steps_it_never_runs_more_than_a_step_ahead_of_the_clock()
    {
        Assert.Equal(49.9, Minute.Tick(10).Shown(3, 0.1)!.Value.TotalSeconds, 6);
    }

    [Fact]
    public void Between_steps_it_never_shows_more_time_than_the_clock_holds()
    {
        var countdown = Minute.Tick(10);

        Assert.Equal(TimeSpan.FromSeconds(50), countdown.Shown(-1, 0.1));
        Assert.Equal(TimeSpan.FromSeconds(50), countdown.Shown(0.5, -0.1));
        Assert.Equal(TimeSpan.FromSeconds(50), countdown.Shown(double.NaN, 0.1));
    }

    [Fact]
    public void Between_steps_it_never_shows_less_than_nothing()
    {
        var countdown = Minute.Tick(59.95);

        Assert.Equal(TimeSpan.Zero, countdown.Shown(1, 0.1));
        Assert.Equal(TimeSpan.Zero, Minute.Tick(61).Shown(0.5, 0.1));
    }

    [Fact]
    public void Shown_frames_count_down_steadily_through_a_step_and_into_the_next()
    {
        const double step = 1.0 / 60;
        var countdown = Minute.Tick(step);
        var shown = new[] { 0.0, 0.25, 0.5, 0.75 }.Select(f => countdown.Shown(f, step)!.Value).ToList();
        shown.Add(countdown.Tick(step).Shown(0, step)!.Value);

        Assert.Equal(shown.OrderDescending(), shown);
        Assert.Equal(shown.Distinct(), shown);
    }

    [Fact]
    public void Once_stopped_it_shows_the_time_left_without_running_on()
    {
        var stopped = Minute.Tick(10).Stop();

        Assert.Equal(TimeSpan.FromSeconds(50), stopped.Shown(0.9, 0.1));
    }
}
