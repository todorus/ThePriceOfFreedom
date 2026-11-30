using System.Numerics;
using BlipsAndBlops.Geometry;

namespace BlipsAndBlops.Tests.geometry.models;

public sealed class OrientedRectangleTests
{
    /// <summary>A 2 by 2 square around the origin.</summary>
    private static readonly OrientedRectangle Square = new(Vector2.Zero, Vector2.One, 0);

    [Fact]
    public void Corners_AreTurnedWithTheAngle()
    {
        var turned = new OrientedRectangle(Vector2.Zero, new Vector2(2, 1), MathF.PI / 2);

        Assert.All(turned.Corners, corner =>
        {
            Assert.Equal(1, MathF.Abs(corner.X), 4);
            Assert.Equal(2, MathF.Abs(corner.Y), 4);
        });
    }

    [Fact]
    public void Overlaps_TellsApartRectanglesWithinAndBeyondTheGap()
    {
        var beside = Square with { Center = new Vector2(2.5f, 0) };

        Assert.False(Square.Overlaps(beside));
        Assert.False(Square.Overlaps(beside, 0.4f));
        Assert.True(Square.Overlaps(beside, 0.6f));
        Assert.True(Square.Overlaps(Square with { Center = new Vector2(1.5f, 1.5f) }));
    }

    [Fact]
    public void Overlaps_SeesTheGapBetweenTurnedRectangles()
    {
        // A diamond whose left tip points at the square's right side, 0.5 away.
        var diamond = new OrientedRectangle(new Vector2(1.5f + MathF.Sqrt(2), 0), Vector2.One, MathF.PI / 4);

        Assert.False(Square.Overlaps(diamond, 0.4f));
        Assert.True(Square.Overlaps(diamond, 0.6f));
    }

    [Fact]
    public void DistanceTo_IsZeroForASegmentCrossingOrInside()
    {
        Assert.Equal(0, Square.DistanceTo(new Vector2(-5, 0), new Vector2(5, 0)));
        Assert.Equal(0, Square.DistanceTo(new Vector2(-0.5f, 0), new Vector2(0.5f, 0)));
    }

    [Fact]
    public void DistanceTo_IsToTheNearestEdgeOrCorner()
    {
        Assert.Equal(2, Square.DistanceTo(new Vector2(-5, 3), new Vector2(5, 3)), 4);
        Assert.Equal(MathF.Sqrt(2), Square.DistanceTo(new Vector2(2, 2), new Vector2(5, 5)), 4);
        // A segment passing a corner diagonally.
        Assert.Equal(MathF.Sqrt(2) / 2, Square.DistanceTo(new Vector2(3, 0), new Vector2(0, 3)), 4);
    }

    [Fact]
    public void Grow_MovesOneSideOut_AndKeepsTheOpposite()
    {
        var grown = Square.Grow(0, 1);

        Assert.Equal(new Vector2(3, 2), grown.Size);
        Assert.Equal(-1, grown.Corners.Min(corner => corner.X), 4);
        Assert.Equal(2, grown.Corners.Max(corner => corner.X), 4);

        var down = Square.Grow(3, 2);
        Assert.Equal(1, down.Corners.Max(corner => corner.Y), 4);
        Assert.Equal(-3, down.Corners.Min(corner => corner.Y), 4);
    }

    [Fact]
    public void Aspect_IsTheLongerSideOverTheShorter()
    {
        Assert.Equal(1, Square.Aspect);
        Assert.Equal(3, new OrientedRectangle(Vector2.Zero, new Vector2(1, 3), 0).Aspect);
    }
}
