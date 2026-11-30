using System.Numerics;
using InteractiveFiction.Buildings.Models;
using InteractiveFiction.Driving.Models;
using BlipsAndBlops.Geometry;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SightClearanceTests
{
    private static readonly HighwayLayout Layout = new();
    private static readonly CameraSettings Camera = new() { Height = 40, Back = 32 };
    private static readonly HighwaySpine Straight = HighwaySpine.Through([new Vector2(0, 0), new Vector2(2000, 0)], 4);

    private static float Outer => Layout.HalfWidth + Layout.WallThickness;

    private static SightClearance Clearance(HighwaySpine spine, float margin = 0) => new(spine, Layout, Camera, 98, 2.4f, margin);

    /// <summary>A footprint square to the road, <paramref name="near"/> to <paramref name="far"/> towards the camera (+Z).</summary>
    private static OrientedRectangle Across(float x, float near, float far) =>
        new(new Vector2(x, (near + far) / 2), new Vector2(5, (far - near) / 2), 0);

    [Fact]
    public void The_plane_runs_through_the_edge_and_the_camera()
    {
        Assert.Equal(-2.5f, SightClearance.PlaneHeight(10, 10, -2.5f, 32, 40), 0.0001f);
        Assert.Equal(40, SightClearance.PlaneHeight(32, 10, -2.5f, 32, 40), 0.0001f);
        Assert.Equal(-2.5f + 42.5f / 2, SightClearance.PlaneHeight(21, 10, -2.5f, 32, 40), 0.0001f);
    }

    [Fact]
    public void Along_a_straight_road_the_ceiling_is_the_plane_to_the_bottom_of_the_deck_above_the_nearest_corner()
    {
        var footprint = Across(500, 15, 25);

        var expected = SightClearance.PlaneHeight(15, Outer, -Layout.DeckDepth, Camera.Back, Camera.Height) - 1.5f;
        Assert.Equal(expected, Clearance(Straight, 1.5f).Ceiling(footprint), 0.01f);
    }

    [Fact]
    public void Nearer_the_camera_a_roof_may_stand_higher()
    {
        var clearance = Clearance(Straight);

        Assert.True(clearance.Ceiling(Across(500, 25, 30)) > clearance.Ceiling(Across(500, 14, 30)));
        Assert.True(clearance.Ceiling(Across(500, 14, 30)) > 0, "a roof just off the road may rise above it");
    }

    [Fact]
    public void Where_the_road_slants_the_ceiling_allows_for_the_camera_following_it()
    {
        var slanted = HighwaySpine.Through([new Vector2(0, 0), new Vector2(2000, -700)], 4);
        var edge = slanted.PointAt(slanted.Project(new Vector2(1000, -350)).Distance, -Outer);

        var onTheSlant = Clearance(slanted).Ceiling(Across(edge.X, edge.Y + 5, edge.Y + 15));
        var onTheStraight = Clearance(Straight).Ceiling(Across(1000, Outer + 5, Outer + 15));

        Assert.True(onTheSlant < onTheStraight);
    }
}
