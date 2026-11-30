using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Domain.Tests.roads.models;

public sealed class CityLimitsTests
{
    /// <summary>A 10 by 10 square from the origin.</summary>
    private static CityLimits Square() =>
        new(ImmutableList.Create(new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(0, 10)));

    [Fact]
    public void Contains_TellsInsideFromOutside()
    {
        var square = Square();

        Assert.True(square.Contains(new Vector2(5, 5)));
        Assert.False(square.Contains(new Vector2(-1, 5)));
        Assert.False(square.Contains(new Vector2(5, 11)));
    }

    [Fact]
    public void Contains_FollowsAConcaveOutline()
    {
        // A U shape: the notch between its arms is outside.
        var u = new CityLimits(ImmutableList.Create(
            new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(7, 10),
            new Vector2(7, 3), new Vector2(3, 3), new Vector2(3, 10), new Vector2(0, 10)));

        Assert.True(u.Contains(new Vector2(1, 8)));
        Assert.False(u.Contains(new Vector2(5, 8)));
        Assert.True(u.Contains(new Vector2(5, 1)));
    }

    [Fact]
    public void WithTooFewPoints_EnclosesNothing()
    {
        var line = CityLimits.Empty.Add(new Vector2(0, 0)).Add(new Vector2(10, 0));

        Assert.False(line.IsClosedArea);
        Assert.False(line.Contains(new Vector2(5, 0)));
    }

    [Fact]
    public void Edges_CloseTheOutline()
    {
        var edges = Square().Edges.ToList();

        Assert.Equal(4, edges.Count);
        Assert.Equal((new Vector2(0, 10), new Vector2(0, 0)), edges[^1]);
    }

    [Fact]
    public void DistanceToEdge_IsToTheNearestEdge()
    {
        Assert.Equal(2, Square().DistanceToEdge(new Vector2(2, 5)), 4);
        Assert.Equal(1, Square().DistanceToEdge(new Vector2(5, 11)), 4);
    }

    [Fact]
    public void Insert_SplitsTheEdgeEndingThere()
    {
        var limits = Square().Insert(1, new Vector2(5, -2));

        Assert.Equal(new Vector2(5, -2), limits.Points[1]);
        Assert.Equal(5, limits.Points.Count);
        Assert.True(limits.Contains(new Vector2(5, -1)));
    }

    [Fact]
    public void MoveAndRemove_ChangeOnePoint()
    {
        var moved = Square().Move(2, new Vector2(20, 20));
        var removed = Square().Remove(2);

        Assert.Equal(new Vector2(20, 20), moved.Points[2]);
        Assert.Equal(3, removed.Points.Count);
        Assert.Equal(4, Square().Points.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => Square().Move(4, Vector2.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Square().Remove(-1));
    }

    [Fact]
    public void ABowTie_IsSelfIntersecting_AndEnclosesNoArea()
    {
        var bowTie = new CityLimits(ImmutableList.Create(
            new Vector2(0, 0), new Vector2(10, 10), new Vector2(10, 0), new Vector2(0, 10)));

        Assert.True(bowTie.IsSelfIntersecting);
        Assert.False(bowTie.IsClosedArea);
        Assert.False(Square().IsSelfIntersecting);
        Assert.True(Square().IsClosedArea);
    }

    [Fact]
    public void Validate_ReportsMissingLimits_TooFewPoints_AndCrossings()
    {
        var network = RoadNetwork.Empty;

        Assert.IsType<NoCityLimits>(Assert.Single(CityLimits.Empty.Validate(network)));
        Assert.IsType<TooFewCityLimitPoints>(Assert.Single(CityLimits.Empty.Add(Vector2.Zero).Validate(network)));
        var bowTie = new CityLimits(ImmutableList.Create(
            new Vector2(0, 0), new Vector2(10, 10), new Vector2(10, 0), new Vector2(0, 10)));
        Assert.IsType<SelfIntersectingCityLimits>(Assert.Single(bowTie.Validate(network)));
        Assert.Empty(Square().Validate(network));
    }

    [Fact]
    public void Validate_ReportsALocationOutside()
    {
        var network = RoadNetwork.Empty
            .AddNode(new RoadNode(new RoadNodeId("in"), new Vector3(5, 0, 5)) { Location = new LocationId("bar") })
            .AddNode(new RoadNode(new RoadNodeId("out"), new Vector3(15, 0, 5)) { Location = new LocationId("docks") })
            .AddNode(new RoadNode(new RoadNodeId("plain"), new Vector3(25, 0, 5)));

        var warning = Assert.IsType<LocationOutsideCityLimits>(Assert.Single(Square().Validate(network)));
        Assert.Equal(new LocationId("docks"), warning.Location);
    }
}
