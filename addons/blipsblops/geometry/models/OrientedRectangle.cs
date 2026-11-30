using System;
using System.Runtime.CompilerServices;
using System.Numerics;

namespace BlipsAndBlops.Geometry;

/// <summary>
/// A rectangle on a plane, turned by an angle: such as the ground a building stands on, in (X, Z) of the world.
/// </summary>
/// <param name="Center">The rectangle's centre.</param>
/// <param name="HalfExtents">Half the rectangle's size: <c>X</c> along <see cref="Along"/>, <c>Y</c> along <see cref="Across"/>.</param>
/// <param name="Angle">How far the rectangle is turned, in radians, from the X axis towards the Z axis.</param>
public sealed record OrientedRectangle(Vector2 Center, Vector2 HalfExtents, float Angle)
{
    /// <summary>The direction of the rectangle's first side.</summary>
    public Vector2 Along => new(MathF.Cos(Angle), MathF.Sin(Angle));

    /// <summary>The direction of the rectangle's second side, square to <see cref="Along"/>.</summary>
    public Vector2 Across => new(-MathF.Sin(Angle), MathF.Cos(Angle));

    /// <summary>The rectangle's size: its length along <see cref="Along"/> and its width along <see cref="Across"/>.</summary>
    public Vector2 Size => 2 * HalfExtents;

    public float Area => 4 * HalfExtents.X * HalfExtents.Y;

    /// <summary>The longer side over the shorter one; 1 for a square.</summary>
    public float Aspect => MathF.Max(HalfExtents.X, HalfExtents.Y) / MathF.Max(MathF.Min(HalfExtents.X, HalfExtents.Y), 1e-6f);

    /// <summary>How far the corners are from the centre.</summary>
    public float Reach => HalfExtents.Length();

    /// <summary>The four corners, going round.</summary>
    public Vector2[] Corners
    {
        get
        {
            var along = Along * HalfExtents.X;
            var across = Across * HalfExtents.Y;
            return [Center - along - across, Center + along - across, Center + along + across, Center - along + across];
        }
    }

    /// <summary>Whether the two rectangles come closer than <paramref name="gap"/>: overlap, touch or nearly so.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public bool Overlaps(OrientedRectangle other, float gap = 0)
    {
        var offset = other.Center - Center;
        var reach = Reach + other.Reach + gap;
        if (offset.LengthSquared() >= reach * reach)
            return false;

        // Separating axes: the sides of both rectangles. Grown by half the gap each, they overlap if no axis parts them.
        return !Parts(Along) && !Parts(Across) && !Parts(other.Along) && !Parts(other.Across);

        bool Parts(Vector2 axis) => MathF.Abs(Vector2.Dot(offset, axis)) >= Radius(axis) + other.Radius(axis) + gap;
    }

    /// <summary>How far the rectangle's edge is from the segment; 0 when they touch or cross.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float DistanceTo(Vector2 start, Vector2 end)
    {
        var localStart = ToLocal(start);
        var localEnd = ToLocal(end);
        if (Clips(localStart, localEnd))
            return 0;

        // Apart, the nearest points are an end of the segment or a corner of the rectangle. In local space the
        // corners are (±X, ±Y).
        var distance = MathF.Min(DistanceFromInside(localStart), DistanceFromInside(localEnd));
        for (var corner = 0; corner < 4; corner++)
        {
            var at = new Vector2(corner % 2 == 0 ? HalfExtents.X : -HalfExtents.X, corner < 2 ? HalfExtents.Y : -HalfExtents.Y);
            distance = MathF.Min(distance, Segment.Distance(at, localStart, localEnd));
        }
        return distance;
    }

    /// <summary>The rectangle grown by <paramref name="amount"/> on one side, the opposite side staying put.</summary>
    /// <param name="side">0: towards <see cref="Along"/>, 1: away from it, 2: towards <see cref="Across"/>, 3: away from it.</param>
    /// <param name="amount">How far the side moves out.</param>
    public OrientedRectangle Grow(int side, float amount)
    {
        var (direction, alongAxis) = side switch
        {
            0 => (Along, true),
            1 => (-Along, true),
            2 => (Across, false),
            3 => (-Across, false),
            _ => throw new ArgumentOutOfRangeException(nameof(side), side, "A rectangle has four sides, 0 to 3."),
        };
        var half = amount / 2;
        return this with
        {
            Center = Center + direction * half,
            HalfExtents = alongAxis ? HalfExtents with { X = HalfExtents.X + half } : HalfExtents with { Y = HalfExtents.Y + half },
        };
    }

    /// <summary>The rectangle scaled about its centre.</summary>
    public OrientedRectangle Scale(float factor) => this with { HalfExtents = HalfExtents * factor };

    /// <summary>How far the rectangle reaches from its centre along an axis.</summary>
    private float Radius(Vector2 axis) =>
        HalfExtents.X * MathF.Abs(Vector2.Dot(Along, axis)) + HalfExtents.Y * MathF.Abs(Vector2.Dot(Across, axis));

    private Vector2 ToLocal(Vector2 point)
    {
        var offset = point - Center;
        return new Vector2(Vector2.Dot(offset, Along), Vector2.Dot(offset, Across));
    }

    /// <summary>How far a local point is from the rectangle; 0 inside it.</summary>
    private float DistanceFromInside(Vector2 local) =>
        new Vector2(MathF.Max(MathF.Abs(local.X) - HalfExtents.X, 0), MathF.Max(MathF.Abs(local.Y) - HalfExtents.Y, 0)).Length();

    /// <summary>Whether a local segment touches the rectangle (Liang–Barsky clipping).</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool Clips(Vector2 start, Vector2 end)
    {
        var delta = end - start;
        var enter = 0f;
        var leave = 1f;
        return Clip(-delta.X, start.X + HalfExtents.X) && Clip(delta.X, HalfExtents.X - start.X)
            && Clip(-delta.Y, start.Y + HalfExtents.Y) && Clip(delta.Y, HalfExtents.Y - start.Y);

        bool Clip(float p, float q)
        {
            if (p == 0)
                return q >= 0;
            var t = q / p;
            if (p < 0)
            {
                if (t > leave)
                    return false;
                enter = MathF.Max(enter, t);
            }
            else
            {
                if (t < enter)
                    return false;
                leave = MathF.Min(leave, t);
            }
            return true;
        }
    }
}
