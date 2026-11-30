using System;
using System.Numerics;

namespace BlipsAndBlops.Geometry;

/// <summary>Measures against a straight segment on a plane.</summary>
public static class Segment
{
    /// <summary>How far <paramref name="point"/> is from the segment from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public static float Distance(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared();
        if (lengthSquared == 0)
            return Vector2.Distance(point, start);
        var along = Math.Clamp(Vector2.Dot(point - start, segment) / lengthSquared, 0, 1);
        return Vector2.Distance(point, start + along * segment);
    }
}
