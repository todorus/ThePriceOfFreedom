using System.Numerics;
using BlipsAndBlops.Graphs;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Domain.Tests.roads.models;

public sealed class RoadNetworkTests
{
    private static RoadNodeId Id(string id) => new(id);

    private static RoadNode At(string id, float x, float z) => new(Id(id), new Vector3(x, 0, z));

    /// <summary>A, B and C in a row, 10 apart, with no roads.</summary>
    private static RoadNetwork Row() =>
        RoadNetwork.Empty.AddNode(At("a", 0, 0)).AddNode(At("b", 10, 0)).AddNode(At("c", 20, 0));

    [Fact]
    public void AddNode_AddsIt()
    {
        var network = RoadNetwork.Empty.AddNode(At("a", 1, 2));

        Assert.Equal(new Vector3(1, 0, 2), network.Node(Id("a")).Position);
    }

    [Fact]
    public void AddNode_WithATakenId_Throws()
    {
        Assert.Throws<DuplicateRoadNodeException>(() => Row().AddNode(At("a", 5, 5)));
    }

    [Fact]
    public void Changes_LeaveTheOriginalAsItWas()
    {
        var original = Row();

        original.Connect(Id("a"), Id("b")).RemoveNode(Id("c")).Tag(Id("a"), new LocationId("bar"));

        Assert.Equal(3, original.Nodes.Count);
        Assert.Empty(original.Roads);
        Assert.Null(original.Node(Id("a")).Location);
    }

    [Fact]
    public void Connect_BuildsARoadThatRunsBothWays()
    {
        var network = Row().Connect(Id("a"), Id("b"));

        Assert.NotNull(network.RoadBetween(Id("a"), Id("b")));
        Assert.NotNull(network.RoadBetween(Id("b"), Id("a")));
    }

    [Fact]
    public void Connect_TwiceInEitherDirection_BuildsOneRoad()
    {
        var network = Row().Connect(Id("a"), Id("b")).Connect(Id("a"), Id("b")).Connect(Id("b"), Id("a"));

        Assert.Single(network.Roads);
    }

    [Fact]
    public void Connect_ANodeToItself_BuildsNothing()
    {
        Assert.Empty(Row().Connect(Id("a"), Id("a")).Roads);
    }

    [Fact]
    public void Connect_AnUnknownNode_Throws()
    {
        Assert.Throws<UnknownRoadNodeException>(() => Row().Connect(Id("a"), Id("x")));
    }

    [Fact]
    public void RemoveRoad_RemovesItInEitherDirection()
    {
        var network = Row().Connect(Id("a"), Id("b")).Connect(Id("b"), Id("c"));

        var removed = network.RemoveRoad(Id("b"), Id("a"));

        Assert.Null(removed.RoadBetween(Id("a"), Id("b")));
        Assert.NotNull(removed.RoadBetween(Id("b"), Id("c")));
        Assert.Equal(3, removed.Nodes.Count);
    }

    [Fact]
    public void RemoveNode_RemovesItsRoadsButNotOthers()
    {
        var network = Row().Connect(Id("a"), Id("b")).Connect(Id("b"), Id("c")).Connect(Id("a"), Id("c"));

        var removed = network.RemoveNode(Id("b"));

        Assert.False(removed.Contains(Id("b")));
        Assert.Equal([new Road(Id("a"), Id("c"))], removed.Roads);
    }

    [Fact]
    public void MoveNode_KeepsItsRoadsAndLocation()
    {
        var network = Row().Connect(Id("a"), Id("b")).Tag(Id("a"), new LocationId("bar"));

        var moved = network.MoveNode(Id("a"), new Vector3(0, 0, 5));

        Assert.Equal(new Vector3(0, 0, 5), moved.Node(Id("a")).Position);
        Assert.Equal(new LocationId("bar"), moved.Node(Id("a")).Location);
        Assert.Single(moved.Roads);
    }

    [Fact]
    public void Tag_PlacesTheLocationAtTheNode()
    {
        var network = Row().Tag(Id("b"), new LocationId("bar"));

        Assert.Equal(Id("b"), network.NodeAt(new LocationId("bar"))?.Id);
    }

    [Fact]
    public void Tag_ALocationThatLiesElsewhere_MovesIt()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar")).Tag(Id("c"), new LocationId("bar"));

        Assert.Null(network.Node(Id("a")).Location);
        Assert.Equal(Id("c"), network.NodeAt(new LocationId("bar"))?.Id);
    }

    [Fact]
    public void AddNode_WithALocationThatLiesElsewhere_MovesIt()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar"))
            .AddNode(At("d", 5, 5) with { Location = new LocationId("bar") });

        Assert.Null(network.Node(Id("a")).Location);
        Assert.Equal(Id("d"), network.NodeAt(new LocationId("bar"))?.Id);
    }

    [Fact]
    public void Untag_KeepsTheNodeAndItsRoads()
    {
        var network = Row().Connect(Id("a"), Id("b")).Tag(Id("a"), new LocationId("bar"));

        var untagged = network.Untag(Id("a"));

        Assert.Null(untagged.Node(Id("a")).Location);
        Assert.Null(untagged.NodeAt(new LocationId("bar")));
        Assert.Single(untagged.Roads);
    }

    [Fact]
    public void Edges_LeadAlongEveryRoadOfTheNode_CostingItsLength()
    {
        var network = Row().Connect(Id("a"), Id("b")).Connect(Id("c"), Id("b"));

        var edges = network.GetEdges(Id("b")).OrderBy(edge => edge.Destination.Value).ToList();

        Assert.Equal([Id("a"), Id("c")], edges.Select(edge => edge.Destination));
        Assert.All(edges, edge => Assert.Equal(10, edge.Cost, 3));
    }

    [Fact]
    public void AStar_FindsTheShortestDrive()
    {
        // a — b — c along the row, and a detour a — d — c through (10, 30).
        var network = Row()
            .AddNode(At("d", 10, 30))
            .Connect(Id("a"), Id("b")).Connect(Id("b"), Id("c"))
            .Connect(Id("a"), Id("d")).Connect(Id("d"), Id("c"));

        var result = AStar.FindPath(Id("a"), Id("c"), network, new RoadDistanceScorer(network));

        Assert.True(result.Succeeded);
        Assert.Equal([Id("b"), Id("c")], result.Path!.Steps.Select(step => step.Destination));
        Assert.Equal(20, result.Path.TotalCost, 3);
    }

    [Fact]
    public void ValidateLocations_EveryRegisteredLocationPlaced_HasNoWarnings()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar")).Tag(Id("c"), new LocationId("docks"));

        Assert.Empty(network.ValidateLocations([new LocationId("docks"), new LocationId("bar")]));
    }

    [Fact]
    public void ValidateLocations_WarnsAboutAPlacedLocationThatIsNotRegistered()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar")).Tag(Id("b"), new LocationId("docks"));

        var warning = Assert.IsType<UnregisteredLocation>(
            Assert.Single(network.ValidateLocations([new LocationId("bar")])));
        Assert.Equal(new LocationId("docks"), warning.Location);
    }

    [Fact]
    public void ValidateLocations_WarnsAboutARegisteredLocationThatIsNotPlaced()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar"));

        var warning = Assert.IsType<UnplacedLocation>(
            Assert.Single(network.ValidateLocations([new LocationId("bar"), new LocationId("tower")])));
        Assert.Equal(new LocationId("tower"), warning.Location);
    }

    [Fact]
    public void ValidateLocations_WithAnEmptyRegistry_WarnsAboutEveryPlacedLocation()
    {
        var network = Row().Tag(Id("a"), new LocationId("bar")).Tag(Id("b"), new LocationId("docks"));

        var warnings = network.ValidateLocations([]).ToList();

        Assert.All(warnings, warning => Assert.IsType<UnregisteredLocation>(warning));
        Assert.Equal(
            [new LocationId("bar"), new LocationId("docks")],
            warnings.Cast<UnregisteredLocation>().Select(warning => warning.Location));
    }

    [Fact]
    public void ValidateLocations_ReportsARepeatedRegistryEntryOnce()
    {
        var warning = Assert.IsType<UnplacedLocation>(
            Assert.Single(Row().ValidateLocations([new LocationId("tower"), new LocationId("tower")])));
        Assert.Equal(new LocationId("tower"), warning.Location);
    }

    [Fact]
    public void Validate_AConnectedNetwork_HasNoWarnings()
    {
        Assert.Empty(Row().Connect(Id("a"), Id("b")).Connect(Id("b"), Id("c")).Validate());
    }

    [Fact]
    public void Validate_WarnsAboutNodesWithoutRoads()
    {
        var network = Row().Connect(Id("a"), Id("b")).Tag(Id("c"), new LocationId("bar"));

        var warning = Assert.IsType<UnconnectedRoadNode>(Assert.Single(network.Validate()));
        Assert.Equal(Id("c"), warning.Node);
        Assert.Contains("\"bar\"", warning.Message);
    }

    [Fact]
    public void Validate_WarnsAboutSeparateNetworks()
    {
        var network = Row().AddNode(At("d", 30, 0)).Connect(Id("a"), Id("b")).Connect(Id("c"), Id("d"));

        var warning = Assert.IsType<SeparateRoadNetworks>(Assert.Single(network.Validate()));
        Assert.Equal(2, warning.Count);
    }

    private static readonly LocationId Docks = new("docks");
    private static readonly LocationId Tower = new("tower");

    /// <summary>
    /// The docks at A and the tower at C, with a straight road through B and a detour through D, far to the side.
    /// </summary>
    private static RoadNetwork TwoRoutes() =>
        Row()
            .AddNode(At("d", 10, 30))
            .Tag(Id("a"), Docks)
            .Tag(Id("c"), Tower)
            .Connect(Id("a"), Id("d")).Connect(Id("d"), Id("c"))
            .Connect(Id("a"), Id("b")).Connect(Id("b"), Id("c"));

    [Fact]
    public void RouteBetween_TakesTheShortestDrive_StartingAtTheFirstLocation()
    {
        var route = TwoRoutes().RouteBetween(Docks, Tower);

        Assert.NotNull(route);
        Assert.Equal(["a", "b", "c"], route.Select(node => node.Id.Value));
    }

    [Fact]
    public void RouteBetween_RunsBothWays()
    {
        var route = TwoRoutes().RouteBetween(Tower, Docks);

        Assert.Equal(["c", "b", "a"], route!.Select(node => node.Id.Value));
    }

    [Fact]
    public void RouteBetween_ALocationAndItself_IsItsNodeAlone()
    {
        var route = TwoRoutes().RouteBetween(Docks, Docks);

        Assert.Equal(["a"], route!.Select(node => node.Id.Value));
    }

    [Fact]
    public void RouteBetween_ALocationThatLiesAtNoNode_IsNull()
    {
        Assert.Null(TwoRoutes().RouteBetween(Docks, new LocationId("moon")));
        Assert.Null(TwoRoutes().RouteBetween(new LocationId("moon"), Tower));
    }

    [Fact]
    public void RouteBetween_LocationsWithoutRoadsBetweenThem_IsNull()
    {
        var network = Row().Tag(Id("a"), Docks).Tag(Id("c"), Tower).Connect(Id("a"), Id("b"));

        Assert.Null(network.RouteBetween(Docks, Tower));
    }

    [Fact]
    public void RouteBetween_DrivesOverARoadOfNoLength()
    {
        var network = Row()
            .AddNode(At("b2", 10, 0))
            .Tag(Id("a"), Docks)
            .Tag(Id("c"), Tower)
            .Connect(Id("a"), Id("b")).Connect(Id("b"), Id("b2")).Connect(Id("b2"), Id("c"));

        var route = network.RouteBetween(Docks, Tower);

        Assert.Equal(["a", "b", "b2", "c"], route!.Select(node => node.Id.Value));
    }
}
