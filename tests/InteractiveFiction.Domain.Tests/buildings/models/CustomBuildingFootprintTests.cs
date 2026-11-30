using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Buildings.Models;

namespace InteractiveFiction.Domain.Tests.buildings.models;

public sealed class CustomBuildingFootprintTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(0.75f)]
    [InlineData(-2.3f)]
    public void Enclose_PreservesOffCenterScaledRotatedBounds(float angle)
    {
        var rotation = Matrix3x2.CreateRotation(angle);
        var offset = new Vector2(5, -7);
        ImmutableList<Vector2> corners = [new(-1, 2), new(3, 2), new(3, 8), new(-1, 8)];
        var transformed = corners.Select(p => Vector2.Transform(p, rotation) + offset).ToImmutableList();
        var footprint = CustomBuildingFootprint.Enclose(transformed, angle);
        Assert.InRange(Vector2.Distance(footprint.Center, Vector2.Transform(new Vector2(1, 5), rotation) + offset), 0, 1e-5f);
        Assert.InRange(Vector2.Distance(footprint.HalfExtents, new Vector2(2, 3)), 0, 1e-5f);
    }

    [Fact]
    public void Enclose_ContainsEveryProjectedCornerEvenWithShear()
    {
        ImmutableList<Vector2> corners = [new(-1, 0), new(2, 0), new(4, 2), new(1, 2)];
        var footprint = CustomBuildingFootprint.Enclose(corners, 0.7f);
        Assert.All(corners, corner =>
        {
            var delta = corner - footprint.Center;
            Assert.True(MathF.Abs(Vector2.Dot(delta, footprint.Along)) <= footprint.HalfExtents.X + 1e-5f);
            Assert.True(MathF.Abs(Vector2.Dot(delta, footprint.Across)) <= footprint.HalfExtents.Y + 1e-5f);
        });
    }
}
