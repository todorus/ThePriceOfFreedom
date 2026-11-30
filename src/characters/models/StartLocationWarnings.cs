using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// Characters do not follow schedules and the character has no start location, so they are nowhere until a story
/// moves them.
/// </summary>
public sealed record NoStartLocation(CharacterId Character) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" has no start location and is nowhere until a story moves them.";
}

/// <summary>The character's start location is not part of the world.</summary>
public sealed record UnknownStartLocation(CharacterId Character, LocationId Location) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" starts at \"{Location}\", which is not one of the world's locations.";
}
