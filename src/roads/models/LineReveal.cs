using System.Numerics;

namespace InteractiveFiction.Roads.Models;

/// <summary>
/// How much of a line drawn in order, such as a route from its origin to its destination, shows while it is being
/// revealed. The line is given as pairs of points (start, end, start, end, …), in the order they are drawn.
/// </summary>
public static class LineReveal
{
    /// <summary>
    /// The pairs that show once <paramref name="fraction"/> of the line's length is drawn, as pairs of points: those
    /// that fit whole, then the one where the drawn length ends, cut there. A fraction of 0 shows nothing and 1 shows
    /// every pair; anything outside is clamped. A trailing odd point is ignored. A line without length shows whole as
    /// soon as any of it is drawn.
    /// </summary>
    public static IReadOnlyList<Vector3> Revealed(IReadOnlyList<Vector3> segments, float fraction)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        var pairs = segments.Count / 2 * 2;
        if (fraction <= 0f || pairs == 0)
            return [];

        var total = 0f;
        for (var i = 0; i < pairs; i += 2)
            total += Vector3.Distance(segments[i], segments[i + 1]);

        var revealed = new List<Vector3>(pairs);
        if (fraction >= 1f || total <= 0f)
        {
            for (var i = 0; i < pairs; i++)
                revealed.Add(segments[i]);
            return revealed;
        }

        var left = fraction * total;
        for (var i = 0; i < pairs && left > 0f; i += 2)
        {
            var (start, end) = (segments[i], segments[i + 1]);
            var length = Vector3.Distance(start, end);
            revealed.Add(start);
            revealed.Add(length <= left ? end : Vector3.Lerp(start, end, left / length));
            left -= length;
        }
        return revealed;
    }
}
