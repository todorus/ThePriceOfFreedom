using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Roads.Models;

/// <summary>A node without roads: the player can never drive to or from it.</summary>
public sealed record UnconnectedRoadNode(RoadNodeId Node, string Description) : WorldWarning
{
    public override string Message => $"{Description} has no roads, so the player can never reach it.";
}

/// <summary>The roads form separate networks, so the player cannot drive from one to another.</summary>
public sealed record SeparateRoadNetworks(int Count) : WorldWarning
{
    public override string Message =>
        $"The roads form {Count} separate networks; the player cannot drive from one to another.";
}

/// <summary>No city limits are drawn, so nothing knows where the city ends and no buildings stand.</summary>
public sealed record NoCityLimits : WorldWarning
{
    public override string Message => "Draw the city limits with the Limit tool, so the city's buildings have room to stand.";
}

/// <summary>The city limits have too few points to enclose an area.</summary>
public sealed record TooFewCityLimitPoints(int Count) : WorldWarning
{
    public override string Message =>
        $"The city limits have {Count} point{(Count == 1 ? "" : "s")}; they need at least 3 to enclose the city.";
}

/// <summary>Edges of the city limits cross, so they do not enclose one area.</summary>
public sealed record SelfIntersectingCityLimits : WorldWarning
{
    public override string Message => "The city limits cross themselves; move their points so they enclose one area.";
}

/// <summary>A location lies outside the city limits.</summary>
public sealed record LocationOutsideCityLimits(LocationId Location) : WorldWarning
{
    public override string Message => $"Location \"{Location}\" lies outside the city limits.";
}

/// <summary>A location on the map that the location registry does not list, so the world does not hold it.</summary>
public sealed record UnregisteredLocation(LocationId Location) : WorldWarning
{
    public override string Message =>
        $"Location \"{Location}\" is on the map but not in the location registry; press Collect on the registry or remove it from the map.";
}

/// <summary>A registered location that lies at no node, so the player can never drive there.</summary>
public sealed record UnplacedLocation(LocationId Location) : WorldWarning
{
    public override string Message =>
        $"Location \"{Location}\" is in the location registry but not on the map; place it with the Location tool.";
}
