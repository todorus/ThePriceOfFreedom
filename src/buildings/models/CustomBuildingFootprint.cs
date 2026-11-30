using System.Collections.Immutable;
using System.Numerics;
using BlipsAndBlops.Geometry;

namespace InteractiveFiction.Buildings.Models;

/// <summary>Encloses a custom model's projected bounds, including off-centre pivots and transformed ancestors.</summary>
public static class CustomBuildingFootprint
{
    public static OrientedRectangle Enclose(ImmutableList<Vector2> corners, float angle)
    {
        if (corners.Count == 0)
            throw new ArgumentException("Supply the projected bounds corners.", nameof(corners));
        var along = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        var across = new Vector2(-along.Y, along.X);
        var projected = corners.Select(point => new Vector2(Vector2.Dot(point, along), Vector2.Dot(point, across))).ToArray();
        var min = projected.Aggregate(Vector2.Min);
        var max = projected.Aggregate(Vector2.Max);
        var middle = (min + max) / 2;
        return new OrientedRectangle(along * middle.X + across * middle.Y, (max - min) / 2, angle);
    }
}
