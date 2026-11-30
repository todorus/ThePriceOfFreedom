using BlipsAndBlops.Graphs;

namespace BlipsAndBlops.Tests.graphs.models;

public sealed class AStarTests
{
    private static readonly IPathScorer<string> NoEstimate = new FixedScorer(0);

    [Fact]
    public void FindPath_TakesTheCheapestRoute_AndKeepsItsTraversals()
    {
        var graph = new TestGraph(
            ("start", "goal", 10, "direct"),
            ("start", "middle", 2, "first"),
            ("middle", "goal", 3, "second"));

        var result = AStar.FindPath("start", "goal", graph, NoEstimate);

        Assert.True(result.Succeeded);
        Assert.Equal("start", result.Path!.Start);
        Assert.Equal(5, result.Path.TotalCost);
        Assert.Equal(["middle", "goal"], result.Path.Steps.Select(step => step.Destination));
        Assert.Equal(["first", "second"], result.Path.Steps.Select(step => step.Traversal));
        Assert.Equal([2d, 3d], result.Path.Steps.Select(step => step.Cost));
    }

    [Fact]
    public void FindPath_FromTheGoal_IsAnEmptyPathThatCostsNothing()
    {
        var result = AStar.FindPath("start", "start", new TestGraph(), NoEstimate);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Path!.Steps);
        Assert.Equal(0, result.Path.TotalCost);
    }

    [Fact]
    public void FindPath_ToANodeNoEdgeLeadsTo_IsUnreachable()
    {
        var result = AStar.FindPath("start", "island", new TestGraph(("start", "middle", 1, "a")), NoEstimate);

        Assert.False(result.Succeeded);
        Assert.Equal(PathfindingFailure.Unreachable, result.Failure);
        Assert.Null(result.Path);
    }

    [Fact]
    public void FindPath_WithAnAdmissibleEstimate_StillFindsTheCheapestRoute()
    {
        var graph = new TestGraph(
            ("start", "near", 1, "a"),
            ("near", "goal", 10, "b"),
            ("start", "far", 4, "c"),
            ("far", "goal", 4, "d"));

        var result = AStar.FindPath("start", "goal", graph, new FixedScorer(1));

        Assert.Equal(["far", "goal"], result.Path!.Steps.Select(step => step.Destination));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void FindPath_RejectsInvalidEdgeCosts(double cost) =>
        Assert.Throws<InvalidOperationException>(() =>
            AStar.FindPath("start", "goal", new TestGraph(("start", "goal", cost, "edge")), NoEstimate));

    [Theory]
    [InlineData(-1)]
    [InlineData(double.PositiveInfinity)]
    public void FindPath_RejectsInvalidEstimates(double estimate) =>
        Assert.Throws<InvalidOperationException>(() =>
            AStar.FindPath("start", "goal", new TestGraph(("start", "goal", 1, "edge")), new FixedScorer(estimate)));

    private sealed class FixedScorer(double estimate) : IPathScorer<string>
    {
        public double Estimate(string from, string goal) => from == goal ? 0 : estimate;
    }

    private sealed class TestGraph(params (string From, string To, double Cost, string Traversal)[] edges)
        : IWeightedGraph<string, string>
    {
        public IEnumerable<WeightedEdge<string, string>> GetEdges(string node) =>
            edges.Where(edge => edge.From == node)
                .Select(edge => new WeightedEdge<string, string>(edge.To, edge.Cost, edge.Traversal));
    }
}
