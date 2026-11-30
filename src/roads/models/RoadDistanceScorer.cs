using System.Numerics;
using BlipsAndBlops.Graphs;

namespace InteractiveFiction.Roads.Models;

/// <summary>
/// Estimates the remaining drive as the straight-line distance, which is never longer than the roads, so
/// <see cref="AStar"/> finds the shortest route over a <see cref="RoadNetwork"/>.
/// </summary>
public sealed class RoadDistanceScorer(RoadNetwork network) : IPathScorer<RoadNodeId>
{
    public double Estimate(RoadNodeId from, RoadNodeId goal) =>
        Vector3.Distance(network.Node(from).Position, network.Node(goal).Position);
}
