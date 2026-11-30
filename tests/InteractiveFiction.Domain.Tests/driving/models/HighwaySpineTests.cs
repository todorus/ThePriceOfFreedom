using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class HighwaySpineTests
{
    private static HighwaySpine Straight(float length = 100) =>
        HighwaySpine.Through([Vector2.Zero, new Vector2(length, 0)], 4);

    private static HighwaySpine Curved() =>
        HighwaySpine.Through([Vector2.Zero, new Vector2(50, 0), new Vector2(100, 20), new Vector2(150, 20), new Vector2(200, 0)], 2);

    [Fact]
    public void A_straight_spine_is_as_long_as_its_control_points_are_apart()
    {
        var spine = Straight();

        Assert.Equal(100, spine.Length, 0.01f);
        Assert.Equal(Vector2.Zero, spine.PositionAt(0));
        Assert.Equal(100, spine.PositionAt(spine.Length).X, 0.01f);
    }

    [Fact]
    public void Its_samples_are_evenly_spaced()
    {
        var spine = Curved();

        for (var i = 1; i < spine.Points.Length - 1; i++)
        {
            Assert.Equal(spine.Spacing, spine.Distances[i] - spine.Distances[i - 1], 0.001f);
            Assert.Equal(spine.Spacing, Vector2.Distance(spine.Points[i], spine.Points[i - 1]), 0.05f);
        }
    }

    [Fact]
    public void It_is_cut_off_at_the_length_asked_for()
    {
        var spine = HighwaySpine.Through([Vector2.Zero, new Vector2(100, 0)], 4, 42);

        Assert.Equal(42, spine.Length, 0.001f);
        Assert.Equal(42, spine.PositionAt(spine.Length).X, 0.01f);
    }

    [Fact]
    public void Distances_beyond_its_ends_are_clamped()
    {
        var spine = Straight();

        Assert.Equal(spine.PositionAt(0), spine.PositionAt(-10));
        Assert.Equal(spine.PositionAt(spine.Length), spine.PositionAt(spine.Length + 10));
    }

    [Fact]
    public void Its_tangents_have_unit_length_and_follow_the_curve()
    {
        var spine = Curved();

        for (var d = 0f; d <= spine.Length; d += 1.3f)
        {
            var tangent = spine.TangentAt(d);
            Assert.Equal(1, tangent.Length(), 0.001f);
            var ahead = spine.PositionAt(MathF.Min(d + 0.5f, spine.Length)) - spine.PositionAt(MathF.Max(d - 0.5f, 0));
            Assert.True(Vector2.Dot(tangent, Vector2.Normalize(ahead)) > 0.99f, $"tangent at {d} strays from the curve");
        }
    }

    [Fact]
    public void Its_normal_points_screen_up_which_is_minus_z_on_a_road_towards_plus_x()
    {
        var normal = Straight().NormalAt(50);

        Assert.Equal(0, normal.X, 0.0001f);
        Assert.Equal(-1, normal.Y, 0.0001f);
    }

    [Theory]
    [InlineData(10f, 0f)]
    [InlineData(37.5f, 3.2f)]
    [InlineData(120f, -5f)]
    [InlineData(199f, 1f)]
    public void A_point_off_the_spine_projects_back_to_where_it_was_placed(float distance, float offset)
    {
        var spine = Curved();
        var point = spine.PointAt(distance, offset);

        var projected = spine.Project(point);

        Assert.Equal(distance, projected.Distance, 0.1f);
        Assert.Equal(offset, projected.Offset, 0.05f);
    }

    [Fact]
    public void A_hint_finds_the_same_point_as_a_full_search()
    {
        var spine = Curved();
        var point = spine.PointAt(130, 2);

        Assert.Equal(spine.Project(point).Distance, spine.Project(point, 128).Distance, 0.001f);
    }

    [Fact]
    public void Points_beyond_its_ends_project_onto_its_ends()
    {
        var spine = Straight();

        Assert.Equal(0, spine.Project(new Vector2(-20, 3)).Distance);
        Assert.Equal(spine.Length, spine.Project(new Vector2(130, -3)).Distance, 0.001f);
    }

    [Fact]
    public void It_needs_two_control_points_and_a_positive_spacing()
    {
        Assert.Throws<ArgumentException>(() => HighwaySpine.Through([Vector2.Zero], 1));
        Assert.Throws<ArgumentException>(() => HighwaySpine.Through([Vector2.Zero, Vector2.UnitX], 0));
    }

    [Fact]
    public void A_slice_is_the_stretch_between_two_distances_starting_at_zero()
    {
        var spine = HighwaySpine.Through([Vector2.Zero, new(60, 10), new(120, -10), new(200, 0)], 2);

        var slice = spine.Slice(40, 130);

        Assert.Equal(90, slice.Length, 0.01f);
        Assert.Equal(spine.PositionAt(40), slice.PositionAt(0));
        Assert.True(Vector2.Distance(spine.PositionAt(85), slice.PositionAt(45)) < 0.01f);
        Assert.True(Vector2.Distance(spine.PositionAt(130), slice.PositionAt(slice.Length)) < 0.01f);
    }

    [Fact]
    public void A_slice_is_clamped_to_the_spines_ends()
    {
        var spine = Straight();

        var slice = spine.Slice(-50, spine.Length + 50);

        Assert.Equal(spine.Length, slice.Length, 0.01f);
    }
}
