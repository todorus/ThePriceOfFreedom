using InteractiveFiction.Items.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Locations.Models;

/// <summary>
/// What the locations feature reads from the <see cref="GameWorld"/>. The world must hold <see cref="Location"/>
/// and <see cref="ItemType"/>.
/// </summary>
public static class LocationWorldExtensions
{
    /// <summary>The location configuration mistakes the designer should know about.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold a type this needs.</exception>
    public static IEnumerable<WorldWarning> ValidateLocations(this GameWorld world) =>
        world.GetAll<Location>()
            .SelectMany(location => world.UnknownItemTypes("location", location.Id.Value, location.Inventory))
            .ToList();
}
