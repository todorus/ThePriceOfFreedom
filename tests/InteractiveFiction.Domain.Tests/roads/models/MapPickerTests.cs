using System.Numerics;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Domain.Tests.roads.models;

public sealed class MapPickerTests
{
    private static readonly RoadNodeId A = new("a");
    private static readonly RoadNodeId B = new("b");
    private static readonly RoadNodeId C = new("c");

    private static readonly Dictionary<RoadNodeId, Vector2> Screen = new()
    {
        [A] = new Vector2(0, 0),
        [B] = new Vector2(100, 0),
        [C] = new Vector2(100, 100),
    };

    private static readonly Road[] Roads = [new(A, B), new(B, C)];

    [Fact]
    public void ANodeWithinReach_IsPicked()
    {
        Assert.Equal(new NodePick(B), MapPicker.Pick(Screen, Roads, new Vector2(104, 3), 10));
    }

    [Fact]
    public void TheNearestNode_Wins()
    {
        var nodes = new Dictionary<RoadNodeId, Vector2> { [A] = new(0, 0), [B] = new(8, 0) };

        Assert.Equal(new NodePick(B), MapPicker.Pick(nodes, [], new Vector2(5, 0), 10));
    }

    [Fact]
    public void ANodeWins_OverTheRoadsEndingAtIt()
    {
        Assert.Equal(new NodePick(A), MapPicker.Pick(Screen, Roads, new Vector2(6, 0), 10));
    }

    [Fact]
    public void ARoadWithinReach_IsPicked_AwayFromItsNodes()
    {
        Assert.Equal(new RoadPick(new Road(A, B)), MapPicker.Pick(Screen, Roads, new Vector2(50, 6), 10));
    }

    [Fact]
    public void NothingWithinReach_PicksNothing()
    {
        Assert.Null(MapPicker.Pick(Screen, Roads, new Vector2(30, 60), 10));
    }

    [Fact]
    public void ARoadWithAHiddenNode_IsNotPicked()
    {
        var visible = new Dictionary<RoadNodeId, Vector2> { [A] = new(0, 0) };

        Assert.Null(MapPicker.Pick(visible, Roads, new Vector2(50, 0), 10));
    }

    [Theory]
    [InlineData(5, 3, 3)]   // beside the segment
    [InlineData(-4, 3, 5)]  // past the start
    [InlineData(14, -3, 5)] // past the end
    public void DistanceToSegment_IsToTheNearestPoint(float x, float y, float expected)
    {
        Assert.Equal(expected, MapPicker.DistanceToSegment(new Vector2(x, y), new Vector2(0, 0), new Vector2(10, 0)), 3);
    }

    private static readonly Vector2?[] Triangle = [new Vector2(0, 0), new Vector2(100, 0), new Vector2(0, 100)];

    [Fact]
    public void PickLimit_PrefersAPoint_OverItsEdges()
    {
        Assert.Equal(new LimitPointPick(1), MapPicker.PickLimit(Triangle, new Vector2(97, 2), 10, edges: true));
    }

    [Fact]
    public void PickLimit_PicksTheEdge_IncludingTheOneClosingTheOutline()
    {
        Assert.Equal(new LimitEdgePick(0), MapPicker.PickLimit(Triangle, new Vector2(50, 4), 10, edges: true));
        Assert.Equal(new LimitEdgePick(2), MapPicker.PickLimit(Triangle, new Vector2(-3, 50), 10, edges: true));
    }

    [Fact]
    public void PickLimit_WithoutEdges_OrAwayFromEverything_PicksNothing()
    {
        Assert.Null(MapPicker.PickLimit(Triangle, new Vector2(50, 4), 10, edges: false));
        Assert.Null(MapPicker.PickLimit(Triangle, new Vector2(40, 40), 10, edges: true));
    }

    [Fact]
    public void PickLimit_SkipsPointsOffScreen_AndTheirEdges()
    {
        Vector2?[] hidden = [new Vector2(0, 0), null, new Vector2(0, 100)];

        Assert.Null(MapPicker.PickLimit(hidden, new Vector2(50, 4), 10, edges: true));
        Assert.Equal(new LimitEdgePick(2), MapPicker.PickLimit(hidden, new Vector2(-3, 50), 10, edges: true));
    }
}
