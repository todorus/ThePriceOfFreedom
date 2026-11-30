using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class DriveTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default;

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void A_drive_that_never_splits_runs_from_the_start_inset_through_the_target_and_on_by_the_run_out(TravelDirection direction)
    {
        var drive = Drive.Generate(Settings, direction, 2000, forks: 0, seed: 1);

        var section = Assert.Single(drive.Network.Sections.Values);
        Assert.Equal(Settings.Bike.StartDistance + 2000 + Settings.Arrival.RunOut, section.Length, 1f);
        Assert.Equal(section.Length, drive.Spine.Length, 0.01f);
        Assert.Equal(2000, drive.Distance);
        Assert.Equal(-Settings.Bike.StartDistance, section.PathStart);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_bike_starts_in_its_lane_its_start_inset_into_the_road(TravelDirection direction)
    {
        var drive = Drive.Generate(Settings, direction, 2000, forks: 2, seed: 1);

        Assert.Equal(0, drive.Start.Path, 0.001f);
        Assert.Equal(Settings.Bike.StartDistance, drive.Start.T, 0.001f);
        Assert.Equal(drive.Layout.LaneOffset(Settings.Bike.StartLane), drive.Start.Offset);
        var expected = direction == TravelDirection.Right ? Settings.Bike.StartDistance : drive.Spine.Length - Settings.Bike.StartDistance;
        Assert.Equal(expected, drive.StartDistance, 0.01f);
    }

    [Fact]
    public void A_drive_splits_as_often_as_it_is_asked_with_the_first_split_open()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 4000, forks: 2, seed: 1);

        Assert.Equal(2, drive.Progress.Plan.Splits.Count);
        Assert.Equal(drive.Progress.NextForkAt!.Value, drive.Network.OpenFork!.Path, 0.5f);
    }

    [Fact]
    public void A_drive_follows_a_plan_it_is_given()
    {
        var plan = RoutePlan.Create(3000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);

        var drive = Drive.Generate(Settings, TravelDirection.Right, plan);

        Assert.Equal(1500, drive.Network.OpenFork!.Path, 0.5f);
        Assert.Equal(ForkSide.Near, drive.Network.OpenFork.Correct);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_remaining_distance_counts_down_to_zero_at_the_target_and_stays_there(TravelDirection direction)
    {
        var drive = Drive.Generate(Settings, direction, 2000, forks: 0, seed: 1);

        Assert.Equal(2000, drive.Remaining(0), 0.01f);
        Assert.Equal(1250, drive.Remaining(750), 0.01f);
        Assert.False(drive.Arrived(1999.5f));
        Assert.Equal(0, drive.Remaining(2000));
        Assert.True(drive.Arrived(2000));
        Assert.Equal(0, drive.Remaining(2300));
        Assert.True(drive.Arrived(2300));
    }

    [Fact]
    public void A_wrong_fork_pushes_the_target_back_by_a_detour_and_builds_the_road_on()
    {
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, TravelDirection.Right, plan) with { Generation = 3 };

        var (taken, fork) = drive.Take(ForkSide.Far)!.Value;

        Assert.False(fork.Correct);
        Assert.Equal(1000, fork.AddedDistance);
        Assert.Equal(3500, taken.Remaining(1500), 0.01f);
        // The detour's own split is a detour of full-width road on from where the junction ends.
        Assert.Equal(taken.Progress.JunctionEnd + 1000, taken.Network.OpenFork!.Path, 0.5f);
        Assert.Equal(1500 + taken.Progress.Junctions, taken.Progress.JunctionEnd, 0.01f);
        Assert.Equal(3, taken.Generation);
        Assert.True(taken.Updates(drive));
        Assert.False(drive.Updates(taken));
        Assert.False(taken.Updates(drive with { Generation = 4 }));
    }

    [Fact]
    public void The_bike_has_taken_a_fork_once_it_is_past_the_nose_of_one_branch()
    {
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, TravelDirection.Right, plan);
        var fork = drive.Network.OpenFork!;

        Assert.Null(drive.Committed(drive.Network.At(fork.Parent, 100, 0)));
        Assert.Null(drive.Committed(drive.Network.At(fork.Far.Section, fork.Far.Nose - 1, 0)));
        Assert.Equal(ForkSide.Far, drive.Committed(drive.Network.At(fork.Far.Section, fork.Far.Nose + 1, 0)));
        Assert.Equal(ForkSide.Near, drive.Committed(drive.Network.At(fork.Near.Section, fork.Near.Nose + 1, 0)));
    }

    [Theory]
    [InlineData(TravelDirection.Right, ForkSide.Far)]
    [InlineData(TravelDirection.Right, ForkSide.Near)]
    [InlineData(TravelDirection.Left, ForkSide.Far)]
    [InlineData(TravelDirection.Left, ForkSide.Near)]
    public void A_bike_that_changes_branch_at_the_last_moment_takes_the_branch_it_changed_to(
        TravelDirection direction, ForkSide first)
    {
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, direction, plan);
        var network = drive.Network;
        var fork = network.OpenFork!;
        var parent = network.Sections[fork.Parent];
        var from = network.Sections[fork.Branch(first).Section];
        var to = network.Sections[fork.Branch(first.Other()).Section];
        var nose = fork.Branch(first.Other()).Nose;
        var layout = network.Layout;

        // In the lanes of the first branch until just before the nose, then across into the other one's.
        Vector2 Ride(float t)
        {
            if (t < 0)
                return parent.Frame.PointAt(parent.Length + t, parent.LaneOffset(layout, first == ForkSide.Near ? 0 : 3));
            var stay = from.Frame.PointAt(t, from.LaneOffset(layout, first == ForkSide.Near ? 0 : 1));
            var change = to.Frame.PointAt(t, to.LaneOffset(layout, first == ForkSide.Near ? 0 : 1));
            var share = Math.Clamp((t - (nose - 25)) / 20, 0, 1);
            return Vector2.Lerp(stay, change, share);
        }

        RoutePoint? bike = null;
        ForkSide? committed = null;
        for (var t = -40f; t < nose + 20 && committed is null; t += 0.5f)
        {
            bike = network.Locate(Ride(t), bike);
            committed = drive.Committed(bike.Value);
        }

        Assert.Equal(first.Other(), committed);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void A_drive_opens_with_only_the_road_the_bike_starts_on(TravelDirection direction)
    {
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, direction, plan) with { Generation = 5 };

        var opening = drive.Opening();

        var start = Assert.Single(opening.Network.Sections.Values);
        Assert.Same(drive.Network.Sections[drive.Start.Section], start);
        Assert.All(opening.Network.Pieces, piece => Assert.Equal(start.Id, piece.Owner));
        // The very pieces of the drive, so what is built for the opening is not built again.
        Assert.All(opening.Network.Pieces, piece => Assert.Contains(piece, drive.Network.Pieces));
        Assert.Equal(drive.Network.Pieces.Count(piece => piece.Owner == start.Id), opening.Network.Pieces.Count);
        Assert.Null(opening.Network.OpenFork);
        Assert.Empty(opening.Network.Links);
        Assert.Equal(drive.Start, opening.Start);
        Assert.Equal(drive.Remaining(0), opening.Remaining(0));
        Assert.Equal(5, opening.Generation);
        // The road through the first split comes after it, as a later version.
        Assert.True(drive.Updates(opening));
        Assert.False(opening.Updates(drive));
    }

    [Fact]
    public void A_drive_that_never_splits_opens_as_it_is()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 2000, forks: 0, seed: 1);

        Assert.Same(drive, drive.Opening());
    }

    [Fact]
    public void A_drive_with_no_split_open_has_none_to_take()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 2000, forks: 0, seed: 1);

        Assert.Null(drive.Take(ForkSide.Near));
        Assert.Same(drive, drive.Prune(0, 400));
        Assert.Null(drive.Outcomes(400));
    }

    [Theory]
    [InlineData(TravelDirection.Right, ForkSide.Near)]
    [InlineData(TravelDirection.Right, ForkSide.Far)]
    [InlineData(TravelDirection.Left, ForkSide.Near)]
    [InlineData(TravelDirection.Left, ForkSide.Far)]
    public void Either_outcome_of_a_split_is_the_fork_taken_and_the_road_dropped_far_behind_its_nose(
        TravelDirection direction, ForkSide side)
    {
        // Two splits close together, so taking the second drops the road of the first.
        var plan = RoutePlan.Create(5000, 1000, Settings.Junction.MinGap, [new(1000, ForkSide.Near), new(2000, ForkSide.Far)]);
        var start = Drive.Generate(Settings, direction, plan) with { Generation = 2 };
        var (drive, _) = start.Take(ForkSide.Near)!.Value;
        var fork = drive.Network.OpenFork!;
        var branch = fork.Branch(side);
        var nose = drive.Network.Sections[branch.Section].PathStart + branch.Nose;

        var (outcome, taken) = drive.Outcomes(400)!.For(side);

        var (expected, expectedFork) = drive.Take(side)!.Value;
        expected = expected.Prune(nose, 400);
        Assert.Equal(expectedFork, taken);
        Assert.Equal(side, taken.Taken);
        Assert.Equal(expected.Revision, outcome.Revision);
        Assert.Equal(expected.Network.Sections.Keys.Order(), outcome.Network.Sections.Keys.Order());
        Assert.Equal(expected.Network.Pieces.Count, outcome.Network.Pieces.Count);
        Assert.Equal(expected.Progress, outcome.Progress);
        Assert.Equal(2, outcome.Generation);
        Assert.True(outcome.Updates(drive));
        // The road far behind is dropped, the branch taken and the road built on from it are not.
        Assert.DoesNotContain(start.Network.First.Id, outcome.Network.Sections.Keys);
        Assert.Contains(branch.Section, outcome.Network.Sections.Keys);
        Assert.NotEqual(fork.Id, outcome.Network.OpenFork?.Id);
    }

    [Fact]
    public void The_outcomes_of_a_split_are_the_same_whenever_they_are_worked_out()
    {
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, TravelDirection.Right, plan);

        var once = drive.Outcomes(400)!;
        var again = drive.Outcomes(400)!;

        foreach (var side in new[] { ForkSide.Near, ForkSide.Far })
        {
            Assert.Equal(once.For(side).Fork, again.For(side).Fork);
            Assert.Equal(once.For(side).Drive.Remaining(1500), again.For(side).Drive.Remaining(1500));
            Assert.Equal(
                once.For(side).Drive.Network.Pieces.Select(piece => (piece.Owner, piece.From, piece.To)),
                again.For(side).Drive.Network.Pieces.Select(piece => (piece.Owner, piece.From, piece.To)));
        }
        Assert.NotEqual(once.Near.Fork.Taken, once.Far.Fork.Taken);
    }

    [Theory]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void A_distance_that_is_no_distance_is_a_drive_that_has_arrived(float distance)
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, distance, forks: 2, seed: 1);

        Assert.Equal(0, drive.Distance);
        Assert.True(drive.Arrived(0));
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_default_run_out_keeps_the_end_of_the_highway_off_screen_through_the_whole_arrival(
        TravelDirection direction)
    {
        const float widestScreen = 2.4f;
        var camera = Settings.Camera.Sanitized();
        var arrival = Settings.Arrival.Sanitized();

        // At top speed, slowing evenly to a standstill, the bike rolls on for half the slow-down at that speed.
        var rolled = Settings.Bike.Sanitized().MaxSpeed * arrival.SlowDownTime / 2;
        // Ahead of the bike, the camera sees all of the screen's width but the margin behind it.
        var ahead = (1 - camera.EdgeMargin) * CameraFraming.VisibleWidth(camera.Distance, camera.FieldOfView, widestScreen);

        Assert.True(arrival.RunOut > rolled + ahead + Settings.Layout.WallThickness,
            $"Run-out {arrival.RunOut} m is shorter than {rolled} m rolled plus {ahead} m in view ({direction}).");
    }

    [Fact]
    public void A_drive_has_no_time_limit_unless_given_one()
    {
        Assert.Null(Drive.Generate(Settings, TravelDirection.Right, 2000, forks: 0, seed: 1).TimeLimit);
    }

    [Fact]
    public void A_drive_keeps_its_time_limit_through_its_opening_its_forks_and_dropping_the_road_behind()
    {
        var limit = TimeSpan.FromSeconds(90);
        var plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, ForkSide.Near)]);
        var drive = Drive.Generate(Settings, TravelDirection.Right, plan) with { TimeLimit = limit };

        var (taken, _) = drive.Take(ForkSide.Far)!.Value;
        var pruned = taken.Prune(2400, 400);

        Assert.Equal(limit, drive.Opening().TimeLimit);
        Assert.Equal(limit, taken.TimeLimit);
        Assert.NotSame(taken, pruned);
        Assert.Equal(limit, pruned.TimeLimit);
    }

    [Fact]
    public void A_seeded_drive_keeps_its_seed_and_is_laid_out_from_it()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 4000, 2, 77);

        Assert.Equal(77, drive.Seed);
        Assert.Equal(Settings.Seeded(77), drive.Settings);
        Assert.Equal(DriveSeed.For(77, DriveSeedPart.Traffic), drive.SeedFor(DriveSeedPart.Traffic));
    }

    [Fact]
    public void The_same_seed_always_gives_the_same_drive()
    {
        var once = Drive.Generate(Settings, TravelDirection.Right, 6000, 3, 9);
        var again = Drive.Generate(Settings, TravelDirection.Right, 6000, 3, 9);

        Assert.Equal(once.Spine.Points, again.Spine.Points);
        Assert.Equal(once.Progress.Plan.Splits, again.Progress.Plan.Splits);
    }

    [Fact]
    public void Another_seed_gives_another_road_with_the_same_distance_and_forks_in_the_same_places()
    {
        var one = Drive.Generate(Settings, TravelDirection.Right, 6000, 3, 1);
        var other = Drive.Generate(Settings, TravelDirection.Right, 6000, 3, 2);

        Assert.NotEqual(one.Spine.Points, other.Spine.Points);
        Assert.Equal(one.Distance, other.Distance);
        Assert.Equal(
            one.Progress.Plan.Splits.Select(split => split.MainDistance),
            other.Progress.Plan.Splits.Select(split => split.MainDistance));
    }

    [Theory]
    [InlineData(3000, 2)]
    [InlineData(3000, 0)]
    [InlineData(500, 6)]
    [InlineData(12000, 9)]
    public void A_drive_has_exactly_the_forks_it_is_asked_for_however_short_it_is(float distance, int forks)
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, distance, forks, 4);

        Assert.Equal(distance, drive.Distance);
        Assert.Equal(forks, drive.Progress.Plan.Splits.Count);
    }

    [Theory]
    [InlineData(3000, 2, false)]
    [InlineData(3000, 2, true)]
    [InlineData(800, 5, false)]
    public void The_full_width_road_between_the_junctions_adds_up_to_the_distance_whichever_forks_are_taken(
        float distance, int forks, bool wrongFirst)
    {
        var stretch = distance / (forks + 1);
        var drive = Drive.Generate(Settings, TravelDirection.Right, distance, forks, 11);
        Assert.Equal(stretch, drive.Progress.NextForkAt!.Value, 0.01f);

        var full = stretch;
        var wrong = wrongFirst;
        while (drive.Network.OpenFork is { } fork)
        {
            var side = wrong ? fork.Correct.Other() : fork.Correct;
            wrong = false;
            var junctionStart = drive.Progress.NextForkAt!.Value;
            drive = drive.Take(side)!.Value.Drive;
            var progress = drive.Progress;
            Assert.True(progress.JunctionEnd > junctionStart, "A junction has a length of its own");
            var next = (progress.NextForkAt ?? progress.Target) - progress.JunctionEnd;
            Assert.Equal(progress.OnDetour ? Settings.Splits.DetourLength : stretch, next, 0.01f);
            if (!progress.OnDetour)
                full += next;
        }

        Assert.Equal(distance, full, 0.1f);
        Assert.Equal(drive.Progress.Target - drive.Progress.JunctionEnd, stretch, 0.01f);
    }

    [Fact]
    public void A_seeded_drive_keeps_its_seed_past_a_fork()
    {
        var drive = Drive.Generate(Settings, TravelDirection.Right, 6000, 3, 5);

        var (taken, _) = drive.Take(ForkSide.Near)!.Value;

        Assert.Equal(drive.Seed, taken.Seed);
        Assert.Equal(drive.Settings, taken.Settings);
        Assert.Equal(drive.Seed, drive.Opening().Seed);
        Assert.Equal(drive.Seed, taken.Prune(2400, 400).Seed);
    }
}
