namespace InteractiveFiction.Locations.Models;

/// <summary>What the player can do at a location on the map.</summary>
public enum MapOptionKind
{
    /// <summary>A conversation there: the player goes there and the story goes on.</summary>
    Conversation,

    /// <summary>A mission that starts there: the journey to its destination is driven first.</summary>
    Mission,
}

/// <summary>
/// A choice the story offers on the map: the story's <paramref name="Index"/> of the choice, what kind it is, the
/// <paramref name="Location"/> it is offered at (a conversation's location, or where a mission starts), what it is
/// (<paramref name="Description"/>), and, for a mission, its <paramref name="Destination"/>.
/// </summary>
public sealed record MapOption(
    int Index,
    MapOptionKind Kind,
    LocationId Location,
    string Description,
    LocationId? Destination = null)
{
    /// <summary>A conversation at <paramref name="location"/>.</summary>
    public static MapOption Conversation(int index, LocationId location, string description) =>
        new(index, MapOptionKind.Conversation, location, description);

    /// <summary>A mission from <paramref name="start"/> to <paramref name="destination"/>.</summary>
    public static MapOption Mission(int index, LocationId start, LocationId destination, string description) =>
        new(index, MapOptionKind.Mission, start, description, destination);

    /// <summary>
    /// The journey the option takes, while the player is at <paramref name="player"/>: to a conversation from where
    /// the player is, none if the player is there already or nowhere; for a mission from its start to its
    /// destination, wherever the player is.
    /// </summary>
    public (LocationId From, LocationId To)? Route(LocationId? player) => Kind switch
    {
        MapOptionKind.Mission when Destination is { } destination => (Location, destination),
        MapOptionKind.Conversation when player is { } here && here != Location => (here, Location),
        _ => null,
    };

    /// <summary>Where the player ends up: the conversation's location, or the mission's destination.</summary>
    public LocationId Arrival => Destination ?? Location;
}

/// <summary>How a map option is drawn, by where the player's attention is.</summary>
public enum MapOptionLook
{
    /// <summary>Its location is not focused.</summary>
    Normal,

    /// <summary>Its location is focused, but another of its options is pointed at.</summary>
    Active,

    /// <summary>It is pointed at: under the mouse, or selected with the keys or a controller.</summary>
    Hover,
}

/// <summary>A map option as it is drawn: the option and its look.</summary>
public sealed record MapOptionView(MapOption Option, MapOptionLook Look);
