using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SpineGeneratorTests
{
    private static readonly SpineSettings Settings = new() { Seed = 7, Length = 2000 };

    [Fact]
    public void The_same_settings_give_the_same_spine()
    {
        Assert.Equal(SpineGenerator.Generate(Settings).Points, SpineGenerator.Generate(Settings).Points);
    }

    [Fact]
    public void Another_seed_gives_another_spine()
    {
        var other = SpineGenerator.Generate(Settings with { Seed = 8 });

        Assert.NotEqual(SpineGenerator.Generate(Settings).Points[^1], other.Points[^1]);
    }

    [Fact]
    public void It_is_as_long_as_asked()
    {
        Assert.Equal(Settings.Length, SpineGenerator.Generate(Settings).Length, 0.01f);
    }

    [Fact]
    public void It_weaves_but_never_turns_further_from_screen_right_than_the_drift_allows()
    {
        var spine = SpineGenerator.Generate(Settings);
        var largest = 0f;

        for (var d = 0f; d <= spine.Length; d += 2)
        {
            var tangent = spine.TangentAt(d);
            largest = MathF.Max(largest, MathF.Abs(MathF.Atan2(tangent.Y, tangent.X)));
        }

        Assert.True(largest <= Settings.MaxDrift + 0.05f, $"turned {largest} rad away");
        Assert.True(largest > Settings.MaxBend / 2, "the road should weave");
    }

    [Fact]
    public void It_starts_at_the_origin_heading_towards_plus_x()
    {
        var spine = SpineGenerator.Generate(Settings);

        Assert.Equal(System.Numerics.Vector2.Zero, spine.PositionAt(0));
        Assert.True(spine.TangentAt(0).X > 0.9f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(MathF.PI)]
    public void A_continued_road_leaves_its_start_the_way_it_arrived_and_turns_back_to_its_course(float course)
    {
        var settings = new SpineSettings();
        var heading = course + 0.6f;

        var points = SpineGenerator.Continue(new Vector2(10, 20), heading, course, 1000, settings, 3);

        Assert.Equal(new Vector2(10, 20), points[0]);
        var first = Vector2.Normalize(points[1] - points[0]);
        Assert.Equal(MathF.Cos(heading), first.X, 0.001f);
        Assert.Equal(MathF.Sin(heading), first.Y, 0.001f);
        var last = Vector2.Normalize(points[^1] - points[^2]);
        var off = MathF.Abs(MathF.IEEERemainder(MathF.Atan2(last.Y, last.X) - course, 2 * MathF.PI));
        Assert.True(off <= settings.MaxDrift + 1e-3f, $"{off} rad off the course");
        var travelled = points.Zip(points.Skip(1)).Sum(pair => Vector2.Distance(pair.First, pair.Second));
        Assert.True(travelled >= 1000);
    }

    [Fact]
    public void A_continued_road_is_the_same_for_the_same_seed()
    {
        var a = SpineGenerator.Continue(Vector2.Zero, 0, 0, 500, new SpineSettings(), 5);
        var b = SpineGenerator.Continue(Vector2.Zero, 0, 0, 500, new SpineSettings(), 5);
        var c = SpineGenerator.Continue(Vector2.Zero, 0, 0, 500, new SpineSettings(), 6);

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }
}
