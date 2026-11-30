using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class LightTrailTests
{
    private static readonly LightTrailSettings Settings = new() { Lifetime = 0.5f, MinSpacing = 0.3f, MaxGap = 10f };

    private static Vector3 At(float x) => new(x, 0.45f, 0);

    [Fact]
    public void A_moving_light_leaves_a_point_at_every_sample()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.1, Settings)
            .Add(At(2), 0.2, Settings);

        Assert.Equal([At(0), At(1), At(2)], trail.Points.Select(p => p.Position));
    }

    [Fact]
    public void The_newest_point_is_where_the_light_is_now()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.1, Settings)
            .Add(At(1.1f), 0.2, Settings);

        Assert.Equal(new TrailPoint(At(1.1f), 0.2), trail.Points[^1]);
    }

    [Fact]
    public void A_newest_point_close_to_the_one_before_it_moves_along_with_the_light()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.1, Settings)
            .Add(At(1.1f), 0.2, Settings)
            .Add(At(1.2f), 0.3, Settings);

        Assert.Equal([At(0), At(1), At(1.2f)], trail.Points.Select(p => p.Position));
    }

    [Fact]
    public void Points_older_than_the_lifetime_are_gone()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.2, Settings)
            .Add(At(2), 0.4, Settings)
            .Add(At(3), 0.6, Settings);

        Assert.Equal([At(1), At(2), At(3)], trail.Points.Select(p => p.Position));
    }

    [Fact]
    public void A_light_that_stands_still_leaves_no_trail()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.1, Settings)
            .Add(At(2), 0.2, Settings);
        for (var t = 0.3; t <= 1.0; t += 0.1)
            trail = trail.Add(At(2), t, Settings);

        Assert.All(trail.Points, p => Assert.Equal(At(2), p.Position));
        Assert.InRange(trail.Points.Count, 1, 2);
    }

    [Fact]
    public void A_slow_light_still_leaves_points_once_it_has_moved_far_enough()
    {
        var trail = LightTrail.Empty;
        for (var i = 0; i <= 10; i++)
            trail = trail.Add(At(i * 0.1f), i * 0.01, Settings);

        Assert.Equal(At(1), trail.Points[^1].Position);
        Assert.True(trail.Points.Count >= 4, $"{trail.Points.Count} points");
        Assert.All(trail.Points.Zip(trail.Points.Skip(1).SkipLast(1)),
            pair => Assert.True(Vector3.Distance(pair.First.Position, pair.Second.Position) >= Settings.MinSpacing - 1e-4f));
    }

    [Fact]
    public void A_jump_further_than_the_max_gap_starts_a_new_trail()
    {
        var trail = LightTrail.Empty
            .Add(At(0), 0, Settings)
            .Add(At(1), 0.1, Settings)
            .Add(At(50), 0.2, Settings);

        Assert.Equal([new TrailPoint(At(50), 0.2)], trail.Points);
    }

    [Theory]
    [InlineData(1.0, 1f)]
    [InlineData(1.25, 0.5f)]
    [InlineData(1.5, 0f)]
    [InlineData(2.0, 0f)]
    public void A_point_fades_out_over_its_lifetime(double now, float fade)
    {
        Assert.Equal(fade, LightTrail.Fade(new TrailPoint(At(0), 1.0), now, Settings), 3);
    }

    [Fact]
    public void Sanitizing_keeps_every_value_in_range()
    {
        var settings = new LightTrailSettings { Lifetime = -1, MinSpacing = -2, MaxGap = -3 }.Sanitized();

        Assert.Equal(0, settings.Lifetime);
        Assert.Equal(0, settings.MinSpacing);
        Assert.Equal(0, settings.MaxGap);
    }

    [Fact]
    public void Without_a_lifetime_nothing_shows()
    {
        Assert.Equal(0, LightTrail.Fade(new TrailPoint(At(0), 1.0), 1.0, new LightTrailSettings { Lifetime = 0 }));
    }
}
