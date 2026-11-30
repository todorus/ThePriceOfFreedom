using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using InteractiveFiction.Buildings.Models;
using InteractiveFiction.Roads.Models;
using BlipsAndBlops.Geometry;

namespace InteractiveFiction.Domain.Tests.buildings.models;

public sealed class BuildingGeneratorTests
{
    [Fact]
    public void Generate_EmptyReservationsPreserveTheExistingCity()
    {
        Assert.Equal(Generate(), BuildingGenerator.Generate(City(), Limits(), Settings, []));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Generate_KeepsClearOfMultipleRotatedReservationsDuringFitAndGrowth(int passes)
    {
        ImmutableList<OrientedRectangle> reserved =
        [new(new Vector2(-1.5f, 1.5f), new Vector2(0.8f, 0.5f), 0.7f),
         new(new Vector2(1.5f, -1.5f), new Vector2(0.5f, 0.8f), -0.4f)];
        var settings = Settings with { GrowPasses = passes };
        var buildings = BuildingGenerator.Generate(City(), Limits(), settings, reserved);
        Assert.NotEmpty(buildings);
        Assert.All(buildings, building => Assert.All(reserved, area =>
            Assert.False(building.Footprint.Overlaps(area, settings.Gap * 0.999f))));
        Assert.Equal(buildings, BuildingGenerator.Generate(City(), Limits(), settings, reserved));
        Assert.Equal(buildings, BuildingGenerator.Generate(City(), Limits(), settings, reserved.Reverse().ToImmutableList()));
    }

    [Fact]
    public void Generate_FullyReservedCityHasNoCuboids()
    {
        Assert.Empty(BuildingGenerator.Generate(City(), Limits(), Settings,
            [new OrientedRectangle(Vector2.Zero, new Vector2(10), 0)]));
    }

    private static readonly BuildingSettings Settings = new() { Seed = 42 };

    /// <summary>
    /// A ring road 6 by 6 around the origin with a cross through it, inside limits 10 by 10, so there is room for
    /// buildings both inside the ring and around it.
    /// </summary>
    private static RoadNetwork City()
    {
        RoadNode At(string id, float x, float z) => new(new RoadNodeId(id), new Vector3(x, 0, z));
        var network = RoadNetwork.Empty
            .AddNode(At("nw", -3, -3)).AddNode(At("ne", 3, -3)).AddNode(At("se", 3, 3)).AddNode(At("sw", -3, 3))
            .AddNode(At("n", 0, -3)).AddNode(At("s", 0, 3)).AddNode(At("w", -3, 0)).AddNode(At("e", 3, 0));
        return new[] { ("nw", "n"), ("n", "ne"), ("ne", "e"), ("e", "se"), ("se", "s"), ("s", "sw"), ("sw", "w"), ("w", "nw"), ("n", "s"), ("w", "e") }
            .Aggregate(network, (current, road) => current.Connect(new RoadNodeId(road.Item1), new RoadNodeId(road.Item2)));
    }

    private static CityLimits Limits() =>
        new(ImmutableList.Create(new Vector2(-5, -5), new Vector2(5, -5), new Vector2(5, 5), new Vector2(-5, 5)));

    private static ImmutableList<Building> Generate(BuildingSettings? settings = null) =>
        BuildingGenerator.Generate(City(), Limits(), settings ?? Settings);

    private static IEnumerable<(Vector2 Start, Vector2 End)> Roads()
    {
        var network = City();
        return network.Roads.Select(road => (
            new Vector2(network.Node(road.A).Position.X, network.Node(road.A).Position.Z),
            new Vector2(network.Node(road.B).Position.X, network.Node(road.B).Position.Z)));
    }

    [Fact]
    public void Generate_WithTheSameSeed_GivesTheSameCity()
    {
        Assert.Equal(Generate(), Generate());
        Assert.NotEqual(Generate(), Generate(Settings with { Seed = 43 }));
    }

    [Fact]
    public void Generate_FillsTheCity()
    {
        var buildings = Generate();

        Assert.True(buildings.Count > 300, $"Only {buildings.Count} buildings.");
        var built = buildings.Sum(building => building.Footprint.Area);
        // The city limits minus the roads' margins.
        Assert.True(built / 100 > 0.3f, $"Buildings cover only {built:P0} of the city.");
    }

    [Fact]
    public void Generate_KeepsClearOfEveryRoad()
    {
        var roads = Roads().ToList();

        Assert.All(Generate(), building => Assert.All(roads, road =>
            Assert.True(building.Footprint.DistanceTo(road.Start, road.End) >= Settings.RoadMargin - 1e-4f)));
    }

    [Fact]
    public void Generate_StaysInsideTheLimits()
    {
        var limits = Limits();

        Assert.All(Generate(), building =>
        {
            Assert.All(building.Footprint.Corners, corner => Assert.True(limits.Contains(corner)));
            Assert.All(limits.Edges, edge =>
                Assert.True(building.Footprint.DistanceTo(edge.Start, edge.End) >= Settings.LimitMargin - 1e-4f));
        });
    }

    [Fact]
    public void Generate_KeepsTheGapBetweenBuildings()
    {
        var buildings = Generate();

        for (var i = 0; i < buildings.Count; i++)
        for (var j = i + 1; j < buildings.Count; j++)
            Assert.False(
                buildings[i].Footprint.Overlaps(buildings[j].Footprint, Settings.Gap * 0.99f),
                $"Buildings {i} and {j} are closer than the gap.");
    }

    [Fact]
    public void Generate_KeepsEveryBuildingWithinItsSizes()
    {
        Assert.All(Generate(), building =>
        {
            var size = building.Footprint.Size;
            Assert.InRange(MathF.Min(size.X, size.Y), Settings.MinSide, Settings.MaxSide);
            Assert.InRange(MathF.Max(size.X, size.Y), Settings.MinSide, Settings.MaxSide + 1e-4f);
            Assert.True(building.Footprint.Aspect <= Settings.MaxAspect + 1e-3f);
            Assert.InRange(building.Height, Settings.MinHeight, Settings.MaxHeight);
        });
    }

    [Fact]
    public void Generate_VariesSizesAndHeights()
    {
        var buildings = Generate();
        var areas = buildings.Select(building => building.Footprint.Area).Order().ToList();
        var heights = buildings.Select(building => building.Height).Order().ToList();

        // The largest tenth of the buildings is several times the size of the smallest tenth.
        Assert.True(areas[areas.Count * 9 / 10] > 4 * areas[areas.Count / 10]);
        Assert.True(heights[heights.Count * 9 / 10] > 4 * heights[heights.Count / 10]);
        Assert.Contains(buildings, building => building.Footprint.Aspect > 1.5f);
    }

    [Fact]
    public void Generate_BuildsOutsideTheRingRoadToo()
    {
        Assert.Contains(Generate(), building =>
            MathF.Abs(building.Footprint.Center.X) > 3.2f || MathF.Abs(building.Footprint.Center.Y) > 3.2f);
    }

    [Fact]
    public void Generate_TurnsBuildingsToTheirNearestRoad()
    {
        // Every road runs along an axis, so every building is turned by about a multiple of a quarter turn.
        Assert.All(Generate(), building =>
        {
            var quarter = MathF.PI / 2;
            var off = MathF.Abs(building.Footprint.Angle - quarter * MathF.Round(building.Footprint.Angle / quarter));
            Assert.True(off <= Settings.AngleJitter + 1e-4f);
        });
    }

    [Fact]
    public void Generate_WithoutAClosedArea_BuildsNothing()
    {
        var line = CityLimits.Empty.Add(new Vector2(-5, 0)).Add(new Vector2(5, 0));

        Assert.Empty(BuildingGenerator.Generate(City(), line, Settings));
        Assert.Empty(BuildingGenerator.Generate(City(), CityLimits.Empty, Settings));
    }

    [Fact]
    public void Generate_WithoutRoads_FillsTheLimits()
    {
        Assert.NotEmpty(BuildingGenerator.Generate(RoadNetwork.Empty, Limits(), Settings));
    }

    [Fact]
    public void Generate_IsQuick()
    {
        Generate();
        var watch = Stopwatch.StartNew();
        var buildings = Generate();
        watch.Stop();

        // Loading the map waits for this; it should take a few frames at most, even on a slow test machine.
        Assert.True(watch.ElapsedMilliseconds < 1000, $"{buildings.Count} buildings took {watch.ElapsedMilliseconds} ms.");
    }
}
