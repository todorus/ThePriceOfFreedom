using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>How the bike's light trail behaves. Lengths are in metres, times in seconds.</summary>
public sealed record LightTrailSettings
{
    /// <summary>How long a point of the trail stays before it has faded out.</summary>
    public float Lifetime { get; init; } = 0.35f;

    /// <summary>How far the light moves before the trail keeps a new point; closer, the newest point just moves along.</summary>
    public float MinSpacing { get; init; } = 0.3f;

    /// <summary>
    /// How far the light may move between two samples and still be joined up. Further, the light was moved rather
    /// than driven there, and the trail starts over.
    /// </summary>
    public float MaxGap { get; init; } = 10f;

    /// <summary>These settings with every value in a range the trail can handle.</summary>
    public LightTrailSettings Sanitized()
    {
        var minSpacing = MathF.Max(MinSpacing, 0);
        return this with
        {
            Lifetime = MathF.Max(Lifetime, 0),
            MinSpacing = minSpacing,
            MaxGap = MathF.Max(MaxGap, minSpacing),
        };
    }
}

/// <summary>Where the light was, and when.</summary>
/// <param name="Position">In world space.</param>
/// <param name="Time">In seconds, on the trail's own clock.</param>
public readonly record struct TrailPoint(Vector3 Position, double Time);

/// <summary>
/// The streak a light leaves behind it: where it has been during the last <see cref="LightTrailSettings.Lifetime"/>,
/// oldest first. The newest point is always where the light is now. The faster the light moves, the longer the trail;
/// a light that stands still leaves none.
/// </summary>
public sealed record LightTrail(ImmutableList<TrailPoint> Points)
{
    /// <summary>No trail, before the light has been anywhere.</summary>
    public static readonly LightTrail Empty = new(ImmutableList<TrailPoint>.Empty);

    /// <summary>
    /// This trail once the light is at <paramref name="position"/> at <paramref name="now"/>: points older than the
    /// lifetime are gone, and the light's position is the newest point. While the newest point is less than
    /// <see cref="LightTrailSettings.MinSpacing"/> from the one before it, the light moves it along; once it is that far,
    /// it stays and the light starts a new one. A light that jumped further than
    /// <see cref="LightTrailSettings.MaxGap"/> starts a new trail.
    /// </summary>
    public LightTrail Add(Vector3 position, double now, LightTrailSettings settings)
    {
        var s = settings.Sanitized();
        var point = new TrailPoint(position, now);

        if (Points.Count > 0 && Vector3.Distance(Points[^1].Position, position) > s.MaxGap)
            return new LightTrail(ImmutableList.Create(point));

        var points = Expire(Points, now, s.Lifetime);
        points = points.Count >= 2 && Vector3.Distance(points[^2].Position, points[^1].Position) < s.MinSpacing
            ? points.SetItem(points.Count - 1, point)
            : points.Add(point);
        return new LightTrail(points);
    }

    /// <summary>How bright <paramref name="point"/> still is at <paramref name="now"/>: 1 when new, 0 once its lifetime is over.</summary>
    public static float Fade(TrailPoint point, double now, LightTrailSettings settings)
    {
        var lifetime = settings.Sanitized().Lifetime;
        if (lifetime <= 0)
            return 0;
        return (float)Math.Clamp(1 - (now - point.Time) / lifetime, 0, 1);
    }

    private static ImmutableList<TrailPoint> Expire(ImmutableList<TrailPoint> points, double now, float lifetime)
    {
        var expired = 0;
        while (expired < points.Count && now - points[expired].Time > lifetime)
            expired++;
        return expired == 0 ? points : points.RemoveRange(0, expired);
    }
}
