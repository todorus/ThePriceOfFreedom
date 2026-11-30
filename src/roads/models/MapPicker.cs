using System.Runtime.CompilerServices;
using System.Numerics;

namespace InteractiveFiction.Roads.Models;

/// <summary>What the cursor points at on the map.</summary>
public abstract record MapPick;

/// <summary>The cursor points at a node.</summary>
public sealed record NodePick(RoadNodeId Node) : MapPick;

/// <summary>The cursor points at a road, away from its nodes.</summary>
public sealed record RoadPick(Road Road) : MapPick;

/// <summary>The cursor points at a point of the city limits.</summary>
public sealed record LimitPointPick(int Index) : MapPick;

/// <summary>The cursor points at an edge of the city limits, away from its points: the edge from point <c>Index</c> to the next.</summary>
public sealed record LimitEdgePick(int Index) : MapPick;

/// <summary>
/// Finds what the cursor points at, in screen space, so a click selects what the designer sees under the cursor
/// whatever the camera's zoom. Nodes win over roads, since a road always ends at its nodes.
/// </summary>
public static class MapPicker
{
    /// <param name="nodes">Where each visible node appears on screen; nodes left out (e.g. behind the camera) are skipped.</param>
    /// <param name="roads">The roads; a road is skipped unless both its nodes are visible.</param>
    /// <param name="cursor">The cursor, on screen.</param>
    /// <param name="radius">How far from the cursor, on screen, something can be and still be picked.</param>
    /// <returns>The nearest node within reach, else the nearest road within reach, else <c>null</c>.</returns>
    public static MapPick? Pick(
        IReadOnlyDictionary<RoadNodeId, Vector2> nodes,
        IEnumerable<Road> roads,
        Vector2 cursor,
        float radius)
    {
        var node = nodes
            .Select(pair => (pair.Key, Distance: Vector2.Distance(pair.Value, cursor)))
            .Where(candidate => candidate.Distance <= radius)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => (RoadNodeId?)candidate.Key)
            .FirstOrDefault();
        if (node is { } picked)
            return new NodePick(picked);

        var road = roads
            .Where(candidate => nodes.ContainsKey(candidate.A) && nodes.ContainsKey(candidate.B))
            .Select(candidate => (Road: candidate, Distance: DistanceToSegment(cursor, nodes[candidate.A], nodes[candidate.B])))
            .Where(candidate => candidate.Distance <= radius)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => candidate.Road)
            .FirstOrDefault();
        return road is null ? null : new RoadPick(road);
    }

    /// <summary>Finds the point or edge of the city limits the cursor points at, in screen space.</summary>
    /// <param name="points">Where each point of the limits appears on screen, in order; <c>null</c> for one that does not (e.g. behind the camera).</param>
    /// <param name="cursor">The cursor, on screen.</param>
    /// <param name="radius">How far from the cursor, on screen, something can be and still be picked.</param>
    /// <param name="edges">Whether edges can be picked too, or only points.</param>
    /// <returns>The nearest point within reach, else the nearest edge within reach, else <c>null</c>.</returns>
    public static MapPick? PickLimit(IReadOnlyList<Vector2?> points, Vector2 cursor, float radius, bool edges)
    {
        var point = points
            .Select((screen, index) => (Index: index, Distance: screen is { } at ? Vector2.Distance(at, cursor) : float.PositiveInfinity))
            .Where(candidate => candidate.Distance <= radius)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => (int?)candidate.Index)
            .FirstOrDefault();
        if (point is { } picked)
            return new LimitPointPick(picked);
        if (!edges || points.Count < 2)
            return null;

        var edge = Enumerable.Range(0, points.Count)
            .Where(index => points[index] is not null && points[(index + 1) % points.Count] is not null)
            .Select(index => (Index: index, Distance: DistanceToSegment(cursor, points[index]!.Value, points[(index + 1) % points.Count]!.Value)))
            .Where(candidate => candidate.Distance <= radius)
            .OrderBy(candidate => candidate.Distance)
            .Select(candidate => (int?)candidate.Index)
            .FirstOrDefault();
        return edge is { } index ? new LimitEdgePick(index) : null;
    }

    /// <summary>The distance from a point to the nearest point of a segment.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared();
        if (lengthSquared == 0)
            return Vector2.Distance(point, start);
        var along = Math.Clamp(Vector2.Dot(point - start, segment) / lengthSquared, 0, 1);
        return Vector2.Distance(point, start + along * segment);
    }
}
