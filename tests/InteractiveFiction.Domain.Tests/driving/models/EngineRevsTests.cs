using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class EngineRevsTests
{
    private const float Tick = 1f / 60;

    private static readonly EngineSettings Settings = new();

    private static EngineRevs Run(EngineRevs revs, float speed, float throttle, float seconds)
    {
        for (var t = 0f; t < seconds; t += Tick)
            revs = revs.Step(speed, throttle, Settings, Tick);
        return revs;
    }

    [Fact]
    public void Its_gears_run_from_first_gear_speed_to_top_gear_speed()
    {
        Assert.Equal(36, Settings.GearSpeed(1), 0.001f);
        Assert.Equal(100, Settings.GearSpeed(6), 0.01f);
        for (var gear = 2; gear <= 6; ++gear)
            Assert.Equal(Settings.GearStep, Settings.GearSpeed(gear) / Settings.GearSpeed(gear - 1), 0.0001f);
    }

    [Fact]
    public void At_the_bikes_start_speed_it_starts_in_first_gear_at_the_rpm_the_road_sets()
    {
        var revs = EngineRevs.Start(new BikeSettings().StartSpeed, Settings);

        Assert.Equal(1, revs.Gear);
        Assert.Equal(28f / 36 * 13000, revs.Rpm, 0.1f);
        Assert.False(revs.Shifting);
    }

    [Theory]
    [InlineData(0f, 1)]
    [InlineData(40f, 2)]
    [InlineData(70f, 5)]
    [InlineData(98f, 6)]
    [InlineData(200f, 6)]
    public void It_starts_in_the_lowest_gear_that_keeps_it_under_the_shift_up_rpm(float speed, int gear)
    {
        var revs = EngineRevs.Start(speed, Settings);

        Assert.Equal(gear, revs.Gear);
        Assert.InRange(revs.Rpm, Settings.IdleRpm, Settings.RedlineRpm);
    }

    [Fact]
    public void It_shifts_up_once_the_road_turns_it_past_the_shift_up_rpm()
    {
        var revs = EngineRevs.Start(30, Settings);
        var shiftSpeed = Settings.ShiftUpRpm / Settings.RedlineRpm * Settings.GearSpeed(1);

        Assert.Equal(1, revs.Step(shiftSpeed - 0.1f, 1, Settings, Tick).Gear);

        var shifted = revs.Step(shiftSpeed + 0.1f, 1, Settings, Tick);
        Assert.Equal(2, shifted.Gear);
        Assert.True(shifted.Shifting);
        Assert.Equal(Settings.ShiftTime, shifted.ShiftLeft, 0.0001f);
    }

    [Fact]
    public void It_shifts_down_once_the_road_lets_it_fall_under_the_shift_down_rpm()
    {
        var revs = EngineRevs.Start(60, Settings);
        Assert.Equal(4, revs.Gear);
        var shiftSpeed = Settings.ShiftDownRpm / Settings.RedlineRpm * Settings.GearSpeed(4);

        Assert.Equal(4, revs.Step(shiftSpeed + 0.1f, 0, Settings, Tick).Gear);

        var shifted = revs.Step(shiftSpeed - 0.1f, 0, Settings, Tick);
        Assert.Equal(3, shifted.Gear);
        Assert.True(shifted.Shifting);
    }

    [Fact]
    public void It_never_shifts_past_top_gear_or_below_first()
    {
        Assert.Equal(6, Run(EngineRevs.Start(100, Settings), 150, 1, 2).Gear);
        Assert.Equal(1, Run(EngineRevs.Start(0, Settings), 0, 0, 2).Gear);
    }

    [Fact]
    public void While_it_shifts_the_throttle_is_cut_and_no_other_shift_starts()
    {
        var shifted = EngineRevs.Start(33, Settings).Step(34, 1, Settings, Tick);
        Assert.Equal(2, shifted.Gear);

        Assert.Equal(0, shifted.Load(1));
        // Fast enough for third gear, but the shift into second is still under way.
        var during = shifted.Step(60, 1, Settings, Tick);
        Assert.Equal(2, during.Gear);
        Assert.Equal(0, during.Load(1));

        var after = Run(shifted, 34, 1, Settings.ShiftTime + Tick);
        Assert.False(after.Shifting);
        Assert.Equal(1, after.Load(1));
    }

    [Fact]
    public void Shifting_up_drops_the_revs_to_the_higher_gear_no_faster_than_they_can_fall()
    {
        var before = EngineRevs.Start(33, Settings);
        var shifted = before.Step(34, 1, Settings, Tick);

        Assert.Equal(before.Rpm - Settings.RevFall * Tick, shifted.Rpm, 0.1f);

        var settled = Run(shifted, 34, 1, 1);
        Assert.Equal(Settings.LockedRpm(34, 2), settled.Rpm, 0.1f);
    }

    [Fact]
    public void Shifting_down_blips_the_revs_up_to_the_lower_gear()
    {
        var shiftSpeed = Settings.ShiftDownRpm / Settings.RedlineRpm * Settings.GearSpeed(4);
        var before = new EngineRevs(Settings.LockedRpm(shiftSpeed + 0.5f, 4), 4, 0);
        var shifted = before.Step(shiftSpeed - 0.1f, 0, Settings, Tick);

        Assert.Equal(3, shifted.Gear);
        Assert.True(shifted.Rpm > before.Rpm);
        Assert.Equal(Settings.LockedRpm(shiftSpeed - 0.1f, 3), Run(shifted, shiftSpeed - 0.1f, 0, 1).Rpm, 0.1f);
    }

    [Fact]
    public void Running_into_traffic_drops_the_revs_at_their_fall_rate_and_shifts_down_one_gear_at_a_time()
    {
        var revs = EngineRevs.Start(90, Settings);
        Assert.Equal(6, revs.Gear);

        var hit = revs.Step(20, 0, Settings, Tick);
        Assert.Equal(revs.Rpm - Settings.RevFall * Tick, hit.Rpm, 0.1f);
        Assert.Equal(5, hit.Gear);

        var gears = new List<int> { hit.Gear };
        for (var t = 0f; t < 2; t += Tick)
        {
            hit = hit.Step(20, 0, Settings, Tick);
            if (hit.Gear != gears[^1])
                gears.Add(hit.Gear);
        }

        Assert.Equal([5, 4, 3, 2, 1], gears);
    }

    [Fact]
    public void Near_a_standstill_the_clutch_slips_between_idle_and_the_launch_rpm()
    {
        Assert.Equal(Settings.IdleRpm, Run(EngineRevs.Start(0, Settings), 0, 0, 1).Rpm, 0.1f);
        Assert.Equal(Settings.IdleRpm, Run(EngineRevs.Start(0, Settings), 0, -1, 1).Rpm, 0.1f);
        Assert.Equal(Settings.LaunchRpm, Run(EngineRevs.Start(0, Settings), 0, 1, 1).Rpm, 0.1f);
        Assert.Equal(
            Settings.IdleRpm + 0.5f * (Settings.LaunchRpm - Settings.IdleRpm),
            Run(EngineRevs.Start(0, Settings), 0, 0.5f, 1).Rpm,
            0.1f);
    }

    [Fact]
    public void Once_the_road_turns_it_faster_than_the_launch_rpm_the_clutch_is_out()
    {
        var speed = 25f;
        Assert.True(Settings.LockedRpm(speed, 1) > Settings.LaunchRpm);

        Assert.Equal(Settings.LockedRpm(speed, 1), Run(EngineRevs.Start(speed, Settings), speed, 1, 1).Rpm, 0.1f);
    }

    [Fact]
    public void At_top_speed_in_top_gear_it_revs_close_to_the_redline_but_never_past_it()
    {
        var topSpeed = new BikeSettings().MaxSpeed;

        Assert.InRange(Run(EngineRevs.Start(topSpeed, Settings), topSpeed, 1, 1).Position(Settings), 0.95f, 1f);
        Assert.Equal(Settings.RedlineRpm, Run(EngineRevs.Start(150, Settings), 150, 1, 1).Rpm, 0.1f);
    }

    [Fact]
    public void At_a_steady_speed_it_settles_in_one_gear_and_stays_there()
    {
        for (var speed = 0f; speed <= 110; speed += 0.5f)
        {
            var start = EngineRevs.Start(speed, Settings);
            var revs = Run(start, speed, 1, 3);
            Assert.Equal(start.Gear, revs.Gear);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    public void From_any_gear_it_moves_towards_the_right_one_without_hunting(int startGear)
    {
        for (var speed = 0f; speed <= 110; speed += 1f)
        {
            var revs = new EngineRevs(Settings.IdleRpm, startGear, 0);
            var gears = new List<int> { startGear };
            for (var t = 0f; t < 3; t += Tick)
            {
                revs = revs.Step(speed, 0, Settings, Tick);
                if (revs.Gear != gears[^1])
                    gears.Add(revs.Gear);
            }

            var ascending = gears.Zip(gears.Skip(1)).All(pair => pair.Second > pair.First);
            var descending = gears.Zip(gears.Skip(1)).All(pair => pair.Second < pair.First);
            Assert.True(ascending || descending, $"Hunted through {string.Join(", ", gears)} at {speed} m/s");
        }
    }

    [Fact]
    public void Riding_flat_out_from_the_start_it_goes_up_through_every_gear_in_order()
    {
        var bikeSettings = new BikeSettings();
        var bike = Bike.Start(bikeSettings);
        var revs = EngineRevs.Start(bike.Speed, Settings);
        var gears = new List<int> { revs.Gear };
        var input = new BikeInput(1, 0);
        for (var t = 0f; t < 10; t += Tick)
        {
            bike = Bike.Step(bike, input, TravelDirection.Right, bikeSettings, Tick);
            revs = revs.Step(bike.Speed, 1, Settings, Tick);
            Assert.InRange(revs.Rpm, Settings.IdleRpm, Settings.RedlineRpm);
            if (revs.Gear != gears[^1])
                gears.Add(revs.Gear);
        }

        Assert.Equal([1, 2, 3, 4, 5, 6], gears);
    }

    [Fact]
    public void Its_position_runs_from_idle_to_the_redline()
    {
        Assert.Equal(0, new EngineRevs(Settings.IdleRpm, 1, 0).Position(Settings));
        Assert.Equal(1, new EngineRevs(Settings.RedlineRpm, 1, 0).Position(Settings));
        Assert.Equal(0.5f, new EngineRevs((Settings.IdleRpm + Settings.RedlineRpm) / 2, 1, 0).Position(Settings), 0.0001f);
        Assert.Equal(0, new EngineRevs(0, 1, 0).Position(Settings));
        Assert.Equal(1, new EngineRevs(20000, 1, 0).Position(Settings));
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(0.4f, 0.4f)]
    [InlineData(0f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(3f, 1f)]
    public void Its_load_is_the_open_throttle(float throttle, float load)
    {
        Assert.Equal(load, new EngineRevs(5000, 2, 0).Load(throttle));
    }

    [Fact]
    public void Going_back_in_time_leaves_it_where_it_is()
    {
        var revs = new EngineRevs(5000, 2, 0.05f);

        Assert.Same(revs, revs.Step(90, 1, Settings, -1));
        Assert.Same(revs, revs.Step(90, 1, Settings, 0));
    }

    [Fact]
    public void Settings_out_of_range_are_brought_into_it()
    {
        var sanitized = new EngineSettings
        {
            IdleRpm = -10, RedlineRpm = -5, LaunchRpm = 99999, GearCount = 0, FirstGearSpeed = 0, TopGearSpeed = -3,
            ShiftUpRpm = 99999, ShiftDownRpm = -4, ShiftTime = -1, RevRise = -1, RevFall = -1,
        }.Sanitized();

        Assert.Equal(0, sanitized.IdleRpm);
        Assert.True(sanitized.RedlineRpm > sanitized.IdleRpm);
        Assert.Equal(sanitized.RedlineRpm, sanitized.LaunchRpm);
        Assert.Equal(1, sanitized.GearCount);
        Assert.True(sanitized.FirstGearSpeed > 0);
        Assert.True(sanitized.TopGearSpeed >= sanitized.FirstGearSpeed);
        Assert.Equal(sanitized.RedlineRpm, sanitized.ShiftUpRpm);
        Assert.Equal(0, sanitized.ShiftDownRpm);
        Assert.Equal(0, sanitized.ShiftTime);
        Assert.Equal(0, sanitized.RevRise);
        Assert.Equal(0, sanitized.RevFall);
        Assert.True(float.IsFinite(new EngineRevs(0, 1, 0).Step(10, 1, sanitized, Tick).Position(sanitized)));
    }

    [Fact]
    public void A_shift_down_rpm_that_would_hunt_is_lowered_under_the_shift_up_rpm_one_gear_step_down()
    {
        var sanitized = (Settings with { ShiftDownRpm = 11000 }).Sanitized();

        Assert.True(sanitized.ShiftDownRpm * sanitized.GearStep < sanitized.ShiftUpRpm);
        Assert.Equal(Settings.ShiftDownRpm, Settings.Sanitized().ShiftDownRpm);
    }
}
