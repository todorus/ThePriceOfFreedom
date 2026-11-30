using System.Collections.Immutable;
using System.Numerics;
using BlipsAndBlops.Graphs;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Roads.Models;

/// <summary>
/// The city's road network: the nodes the player drives through, the roads between them, and which nodes the
/// game's locations lie at. Every change returns a new network. It is a weighted graph whose cost is the length of
/// each road, so <see cref="AStar"/> and <see cref="Dijkstra"/> can route over it.
/// </summary>
public sealed record RoadNetwork : IWeightedGraph<RoadNodeId, Road>
{
    public static readonly RoadNetwork Empty = new(ImmutableList<RoadNode>.Empty, ImmutableList<Road>.Empty);

    /// <summary>A network of the given nodes and roads. Use <see cref="Connect"/> to keep its rules.</summary>
    public RoadNetwork(ImmutableList<RoadNode> nodes, ImmutableList<Road> roads)
    {
        Nodes = nodes;
        Roads = roads;
    }

    public ImmutableList<RoadNode> Nodes { get; init; }

    public ImmutableList<Road> Roads { get; init; }

    public bool Contains(RoadNodeId id) => Nodes.Exists(node => node.Id == id);

    /// <exception cref="UnknownRoadNodeException">The network has no such node.</exception>
    public RoadNode Node(RoadNodeId id) =>
        Nodes.Find(node => node.Id == id) ?? throw new UnknownRoadNodeException(id);

    /// <summary>The node the location lies at, or <c>null</c> when it lies at none.</summary>
    public RoadNode? NodeAt(LocationId location) => Nodes.Find(node => node.Location == location);

    /// <summary>The roads that start or end at the node.</summary>
    public IEnumerable<Road> RoadsOf(RoadNodeId id) => Roads.Where(road => road.Touches(id));

    /// <summary>The road between the two nodes, in either direction, or <c>null</c> when there is none.</summary>
    public Road? RoadBetween(RoadNodeId first, RoadNodeId second) =>
        Roads.Find(road => road.Connects(first, second));

    /// <exception cref="DuplicateRoadNodeException">The network already has a node with this id.</exception>
    public RoadNetwork AddNode(RoadNode node)
    {
        if (Contains(node.Id))
            throw new DuplicateRoadNodeException(node.Id);
        var network = this with { Nodes = Nodes.Add(node) };
        return node.Location is { } location ? network.Tag(node.Id, location) : network;
    }

    /// <exception cref="UnknownRoadNodeException">The network has no such node.</exception>
    public RoadNetwork MoveNode(RoadNodeId id, Vector3 position) => Replace(Node(id) with { Position = position });

    /// <summary>
    /// Builds a road between two nodes. A road from a node to itself, or one that already exists in either
    /// direction, leaves the network as it is.
    /// </summary>
    /// <exception cref="UnknownRoadNodeException">The network does not have one of the nodes.</exception>
    public RoadNetwork Connect(RoadNodeId first, RoadNodeId second)
    {
        Node(first);
        Node(second);
        if (first == second || RoadBetween(first, second) is not null)
            return this;
        return this with { Roads = Roads.Add(new Road(first, second)) };
    }

    /// <summary>Removes the road between two nodes, in either direction. Without one, nothing changes.</summary>
    public RoadNetwork RemoveRoad(RoadNodeId first, RoadNodeId second) =>
        this with { Roads = Roads.RemoveAll(road => road.Connects(first, second)) };

    /// <summary>Removes the node and every road that starts or ends at it.</summary>
    /// <exception cref="UnknownRoadNodeException">The network has no such node.</exception>
    public RoadNetwork RemoveNode(RoadNodeId id)
    {
        Node(id);
        return this with
        {
            Nodes = Nodes.RemoveAll(node => node.Id == id),
            Roads = Roads.RemoveAll(road => road.Touches(id)),
        };
    }

    /// <summary>
    /// Places the location at the node. A location lies at one node only, so a node that held it before no longer
    /// does. A node holds one location, so this replaces the one it held.
    /// </summary>
    /// <exception cref="UnknownRoadNodeException">The network has no such node.</exception>
    public RoadNetwork Tag(RoadNodeId id, LocationId location)
    {
        var node = Node(id);
        var nodes = Nodes.Select(other =>
            other.Id == id ? node with { Location = location }
            : other.Location == location ? other with { Location = null }
            : other);
        return this with { Nodes = nodes.ToImmutableList() };
    }

    /// <summary>Makes the node a plain road node again. The node and its roads stay.</summary>
    /// <exception cref="UnknownRoadNodeException">The network has no such node.</exception>
    public RoadNetwork Untag(RoadNodeId id) => Replace(Node(id) with { Location = null });

    /// <summary>The length of the road.</summary>
    /// <exception cref="UnknownRoadNodeException">The network does not have one of its nodes.</exception>
    public float Length(Road road) => Vector3.Distance(Node(road.A).Position, Node(road.B).Position);

    /// <summary>
    /// The roads leaving the node, each costing its length. A road between two nodes on the same spot costs
    /// <see cref="ShortestCost"/>, since a route search needs every road to cost something.
    /// </summary>
    public IEnumerable<WeightedEdge<RoadNodeId, Road>> GetEdges(RoadNodeId node) =>
        RoadsOf(node).Select(road =>
            new WeightedEdge<RoadNodeId, Road>(road.Other(node), Math.Max(Length(road), ShortestCost), road));

    /// <summary>What a road of no length costs to drive.</summary>
    public const double ShortestCost = 1e-6;

    /// <summary>
    /// The shortest drive between two locations: every node driven through, starting at <paramref name="from"/>'s
    /// node and ending at <paramref name="to"/>'s. A location to itself is its node alone.
    /// </summary>
    /// <returns>The route, or <c>null</c> when a location lies at no node or no roads lead from one to the other.</returns>
    public ImmutableList<RoadNode>? RouteBetween(LocationId from, LocationId to)
    {
        if (NodeAt(from) is not { } start || NodeAt(to) is not { } goal)
            return null;

        var result = AStar.FindPath(start.Id, goal.Id, this, new RoadDistanceScorer(this));
        if (result.Path is not { } path)
            return null;

        return path.Steps.Select(step => Node(step.Destination)).Prepend(start).ToImmutableList();
    }

    /// <summary>The mistakes in the network the designer should know about.</summary>
    public IEnumerable<WorldWarning> Validate()
    {
        var connected = Nodes.Where(node => RoadsOf(node.Id).Any()).ToList();
        foreach (var node in Nodes.Except(connected))
            yield return new UnconnectedRoadNode(node.Id, Describe(node));

        var parts = CountParts(connected.Select(node => node.Id));
        if (parts > 1)
            yield return new SeparateRoadNetworks(parts);
    }

    /// <summary>
    /// The mismatches between the locations on the map and the game's registered locations: a location placed on
    /// the map that is not registered, and a registered location that lies at no node. Each is reported once, in the
    /// order of the map's nodes and then of <paramref name="registered"/>.
    /// </summary>
    public IEnumerable<WorldWarning> ValidateLocations(IEnumerable<LocationId> registered)
    {
        var known = registered.Distinct().ToList();
        var placed = Nodes.Select(node => node.Location).OfType<LocationId>().Distinct().ToList();
        foreach (var location in placed.Except(known))
            yield return new UnregisteredLocation(location);
        foreach (var location in known.Except(placed))
            yield return new UnplacedLocation(location);
    }

    private static string Describe(RoadNode node) =>
        node.Location is { } location ? $"Location \"{location}\"" : $"Road node at {Format(node.Position)}";

    private static string Format(Vector3 position) => $"({position.X:0.#}, {position.Z:0.#})";

    private int CountParts(IEnumerable<RoadNodeId> nodes)
    {
        var unvisited = nodes.ToHashSet();
        var parts = 0;
        while (unvisited.Count > 0)
        {
            parts++;
            var pending = new Stack<RoadNodeId>();
            pending.Push(unvisited.First());
            while (pending.TryPop(out var current))
            {
                if (!unvisited.Remove(current))
                    continue;
                foreach (var road in RoadsOf(current))
                    pending.Push(road.Other(current));
            }
        }
        return parts;
    }

    private RoadNetwork Replace(RoadNode node) =>
        this with { Nodes = Nodes.Select(other => other.Id == node.Id ? node : other).ToImmutableList() };
}
