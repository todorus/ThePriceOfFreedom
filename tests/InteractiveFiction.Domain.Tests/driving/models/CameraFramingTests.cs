using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class CameraFramingTests
{
    private const float Aspect = 16f / 9;
    private static readonly CameraSettings Settings = new() { Height = 30, Back = 40, FieldOfView = 50, EdgeMargin = 0.25f };

    /// <summary>Where on the screen, from 0 (left edge) to 1 (right edge), a point on the focus's row appears.</summary>
    private static float ScreenX(float x, Vector2 focus)
    {
        var width = CameraFraming.VisibleWidth(Settings.Distance, Settings.FieldOfView, Aspect);
        return 0.5f + (x - focus.X) / width;
    }

    [Fact]
    public void It_is_as_far_from_the_road_as_its_height_and_back_put_it()
    {
        Assert.Equal(50, Settings.Distance, 0.001f);
        Assert.Equal(new Vector3(10, 30, 45), CameraFraming.Position(new Vector2(10, 5), Settings));
    }

    [Fact]
    public void The_visible_width_follows_the_field_of_view_and_aspect()
    {
        Assert.Equal(2 * 10 * MathF.Tan(MathF.PI / 8) * 2, CameraFraming.VisibleWidth(10, 45, 2), 0.0001f);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 0.25f)]
    [InlineData(TravelDirection.Left, 0.75f)]
    public void It_keeps_the_bike_at_the_margin_from_the_edge_behind_it(TravelDirection direction, float screenX)
    {
        var focus = CameraFraming.Focus(100, 7, Settings, Aspect, direction);

        Assert.Equal(screenX, ScreenX(100, focus), 0.0001f);
        Assert.Equal(7, focus.Y);
    }

    [Fact]
    public void A_wider_margin_moves_the_bike_further_in()
    {
        var focus = CameraFraming.Focus(0, 0, Settings with { EdgeMargin = 0.4f }, Aspect, TravelDirection.Right);

        Assert.Equal(0.4f, ScreenX(0, focus), 0.0001f);
    }

    [Fact]
    public void Following_closes_the_gap_by_the_same_share_whatever_the_frame_rate()
    {
        var once = CameraFraming.Follow(0, 10, 4, 0.5f);
        var twice = CameraFraming.Follow(CameraFraming.Follow(0, 10, 4, 0.25f), 10, 4, 0.25f);

        Assert.Equal(once, twice, 0.0001f);
        Assert.InRange(once, 0, 10);
        Assert.Equal(10, CameraFraming.Follow(0, 10, 4, 100), 0.0001f);
    }
}
