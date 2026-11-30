using BlipsAndBlops.Graphs;

namespace BlipsAndBlops.Tests.graphs.models;

public sealed class DijkstraTests
{
    [Fact]
    public void Fill_RecordsCostsReachabilityAndReconstructsTheSelectedTraversals()
    {
        var tree = Dijkstra.Fill("start", new TestGraph(
            ("start", "slow", 8, "slow"),
            ("start", "middle", 2, "first"),
            ("middle", "goal", 3, "second")));

        Assert.True(tree.CanReach("goal"));
        Assert.False(tree.CanReach("missing"));
        Assert.Equal(5, tree.CostTo("goal"));
        Assert.False(tree.TryGetCost("missing", out _));
        Assert.Equal(["middle", "goal"], tree.PathTo("goal").Path!.Steps.Select(step => step.Destination));
        Assert.Equal(["first", "second"], tree.PathTo("goal").Path!.Steps.Select(step => step.Traversal));
        Assert.Equal(PathfindingFailure.Unreachable, tree.PathTo("missing").Failure);
    }

    [Fact]
    public void Fill_PreservesGraphEdgeOrderWhenRoutesHaveEqualCost()
    {
        var tree = Dijkstra.Fill("start", new TestGraph(
            ("start", "first", 1, "first"),
            ("start", "second", 1, "second"),
            ("first", "goal", 1, "via-first"),
            ("second", "goal", 1, "via-second")));

        Assert.Equal("first", tree.PathTo("goal").Path!.Steps[0].Destination);
    }

    [Fact]
    public void Fill_StartHasAnEmptyZeroCostPath()
    {
        var tree = Dijkstra.Fill("start", new TestGraph());

        Assert.Equal(0, tree.CostTo("start"));
        Assert.Empty(tree.PathTo("start").Path!.Steps);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Fill_RejectsInvalidEdgeCosts(double cost) =>
        Assert.Throws<InvalidOperationException>(() =>
            Dijkstra.Fill("start", new TestGraph(("start", "goal", cost, "move"))));

    [Fact]
    public void FillCosts_FromSeveralSources_TakesTheNearestForEveryNode()
    {
        var graph = new TestGraph(
            ("a", "b", 1, "ab"), ("b", "c", 1, "bc"), ("c", "d", 1, "cd"),
            ("e", "d", 1, "ed"), ("d", "c", 5, "dc"));

        var costs = Dijkstra.FillCosts(["a", "e", "a"], graph);

        Assert.Equal(0, costs["a"]);
        Assert.Equal(0, costs["e"]);
        Assert.Equal(1, costs["b"]);
        Assert.Equal(2, costs["c"]);
        Assert.Equal(1, costs["d"]);
        Assert.Equal(5, costs.Count);
    }

    [Fact]
    public void FillCosts_WithoutSources_ReachesNothing() =>
        Assert.Empty(Dijkstra.FillCosts(Array.Empty<string>(), new TestGraph(("a", "b", 1, "ab"))));

    [Fact]
    public void AReversedGraph_LeadsBackAlongEveryEdge_AtTheSameCost()
    {
        var forward = new TestGraph(("low", "high", 2, "up"), ("high", "low", 1, "down"), ("low", "side", 1, "walk"));

        var reverse = ReverseGraph<string, string>.Of(["low", "high", "side"], forward);

        Assert.Equal([("low", 2d, "up")], reverse.GetEdges("high").Select(edge => (edge.Destination, edge.Cost, edge.Traversal)));
        Assert.Equal([("high", 1d, "down")], reverse.GetEdges("low").Select(edge => (edge.Destination, edge.Cost, edge.Traversal)));
        Assert.Equal(["low"], reverse.GetEdges("side").Select(edge => edge.Destination));
        Assert.Empty(reverse.GetEdges("nowhere"));
        // Reaching "high" costs 2 from "low", which a forward search from "high" (cost 1) would miss.
        Assert.Equal(2, Dijkstra.FillCosts(["high"], reverse)["low"]);
    }

    private sealed class TestGraph(params (string From, string To, double Cost, string Traversal)[] edges)
        : IWeightedGraph<string, string>
    {
        public IEnumerable<WeightedEdge<string, string>> GetEdges(string node) =>
            edges.Where(edge => edge.From == node)
                .Select(edge => new WeightedEdge<string, string>(edge.To, edge.Cost, edge.Traversal));
    }
}
