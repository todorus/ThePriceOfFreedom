using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class HighwayLayoutTests
{
    private static readonly HighwayLayout Layout = new() { LaneCount = 4, LaneWidth = 3, ShoulderWidth = 1 };

    [Fact]
    public void Its_lanes_sit_side_by_side_around_the_spine_from_screen_down_to_screen_up()
    {
        Assert.Equal([-4.5f, -1.5f, 1.5f, 4.5f], Enumerable.Range(0, 4).Select(Layout.LaneOffset));
    }

    [Fact]
    public void Its_walls_stand_beyond_the_shoulders()
    {
        Assert.Equal(12, Layout.RoadWidth);
        Assert.Equal(7, Layout.HalfWidth);
    }

    [Theory]
    [InlineData(-6f, 0)]
    [InlineData(-1f, 1)]
    [InlineData(0.2f, 2)]
    [InlineData(5f, 3)]
    [InlineData(40f, 3)]
    public void An_offset_belongs_to_the_nearest_lane(float offset, int lane)
    {
        Assert.Equal(lane, Layout.LaneAt(offset));
    }

    [Fact]
    public void A_lane_outside_the_road_is_clamped()
    {
        Assert.Equal(Layout.LaneOffset(3), Layout.LaneOffset(9));
        Assert.Equal(Layout.LaneOffset(0), Layout.LaneOffset(-1));
    }

    [Theory]
    [InlineData(TravelDirection.Right, 1, 20f)]
    [InlineData(TravelDirection.Left, -1, 980f)]
    public void A_journey_starts_at_the_end_it_travels_away_from(TravelDirection direction, int sign, float start)
    {
        Assert.Equal(sign, direction.Sign());
        Assert.Equal(start, direction.StartOn(1000, 20));
    }
}
