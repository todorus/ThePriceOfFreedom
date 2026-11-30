using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Roads.Models;

/// <summary>
/// The city's outline: a closed polygon on the map's ground plane, inside which the city's buildings stand. Its
/// points are on the ground plane, as (X, Z) of the map; the last point joins the first. Every change returns new
/// limits.
/// </summary>
public sealed record CityLimits(ImmutableList<Vector2> Points)
{
    public static readonly CityLimits Empty = new(ImmutableList<Vector2>.Empty);

    /// <summary>The edges, each from a point to the next; the last one closes the outline.</summary>
    public IEnumerable<(Vector2 Start, Vector2 End)> Edges =>
        Points.Count < 2
            ? []
            : Points.Select((point, index) => (point, Points[(index + 1) % Points.Count]));

    /// <summary>Whether the limits enclose an area: three points or more, and no edge crossing another.</summary>
    public bool IsClosedArea => Points.Count >= 3 && !IsSelfIntersecting && MathF.Abs(SignedArea) > 1e-6f;

    /// <summary>Whether two edges of the outline cross, so it does not enclose one area.</summary>
    public bool IsSelfIntersecting
    {
        get
        {
            var edges = Edges.ToList();
            for (var i = 0; i < edges.Count; i++)
            for (var j = i + 1; j < edges.Count; j++)
            {
                // Neighbouring edges share a point; that is no crossing.
                if (j == i + 1 || (i == 0 && j == edges.Count - 1))
                    continue;
                if (Cross(edges[i].Start, edges[i].End, edges[j].Start, edges[j].End))
                    return true;
            }
            return false;
        }
    }

    /// <summary>The enclosed area, positive when the points run counter-clockwise in (X, Z).</summary>
    public float SignedArea =>
        Edges.Sum(edge => edge.Start.X * edge.End.Y - edge.End.X * edge.Start.Y) / 2;

    /// <summary>Adds a point after the last one.</summary>
    public CityLimits Add(Vector2 point) => this with { Points = Points.Add(point) };

    /// <summary>Inserts a point at the index, so it splits the edge that ended there.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is not in <c>0..Points.Count</c>.</exception>
    public CityLimits Insert(int index, Vector2 point)
    {
        if (index < 0 || index > Points.Count)
            throw new ArgumentOutOfRangeException(nameof(index), index, "The city limits have no such point.");
        return this with { Points = Points.Insert(index, point) };
    }

    /// <exception cref="ArgumentOutOfRangeException">The limits have no point at the index.</exception>
    public CityLimits Move(int index, Vector2 point) => this with { Points = Points.SetItem(Check(index), point) };

    /// <exception cref="ArgumentOutOfRangeException">The limits have no point at the index.</exception>
    public CityLimits Remove(int index) => this with { Points = Points.RemoveAt(Check(index)) };

    /// <summary>Whether the point lies inside the outline (even-odd rule). Limits that enclose nothing contain nothing.</summary>
    public bool Contains(Vector2 point)
    {
        if (Points.Count < 3)
            return false;
        var inside = false;
        foreach (var (start, end) in Edges)
        {
            if ((start.Y > point.Y) != (end.Y > point.Y)
                && point.X < start.X + (point.Y - start.Y) / (end.Y - start.Y) * (end.X - start.X))
                inside = !inside;
        }
        return inside;
    }

    /// <summary>How far the point is from the nearest edge, inside or out; infinite without edges.</summary>
    public float DistanceToEdge(Vector2 point) =>
        Edges.Select(edge => MapPicker.DistanceToSegment(point, edge.Start, edge.End))
            .DefaultIfEmpty(float.PositiveInfinity)
            .Min();

    /// <summary>The mistakes in the limits the designer should know about, given the network they surround.</summary>
    public IEnumerable<WorldWarning> Validate(RoadNetwork network)
    {
        if (Points.Count == 0)
        {
            yield return new NoCityLimits();
            yield break;
        }
        if (Points.Count < 3)
        {
            yield return new TooFewCityLimitPoints(Points.Count);
            yield break;
        }
        if (IsSelfIntersecting)
        {
            yield return new SelfIntersectingCityLimits();
            yield break;
        }
        foreach (var node in network.Nodes.Where(node => node.Location is not null))
        {
            if (!Contains(new Vector2(node.Position.X, node.Position.Z)))
                yield return new LocationOutsideCityLimits(node.Location!.Value);
        }
    }

    private int Check(int index) =>
        index >= 0 && index < Points.Count
            ? index
            : throw new ArgumentOutOfRangeException(nameof(index), index, "The city limits have no such point.");

    /// <summary>Whether two segments cross or touch.</summary>
    private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var d1 = Side(c, d, a);
        var d2 = Side(c, d, b);
        var d3 = Side(a, b, c);
        var d4 = Side(a, b, d);
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
            return true;
        return (d1 == 0 && OnSegment(c, d, a)) || (d2 == 0 && OnSegment(c, d, b))
            || (d3 == 0 && OnSegment(a, b, c)) || (d4 == 0 && OnSegment(a, b, d));
    }

    private static float Side(Vector2 start, Vector2 end, Vector2 point) =>
        (end.X - start.X) * (point.Y - start.Y) - (end.Y - start.Y) * (point.X - start.X);

    private static bool OnSegment(Vector2 start, Vector2 end, Vector2 point) =>
        point.X >= MathF.Min(start.X, end.X) && point.X <= MathF.Max(start.X, end.X)
        && point.Y >= MathF.Min(start.Y, end.Y) && point.Y <= MathF.Max(start.Y, end.Y);
}
