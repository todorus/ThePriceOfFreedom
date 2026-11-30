using InteractiveFiction.Gameplay.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// What stories can do with characters: read their names and where they are, now or at a given time slot, and move
/// them to another location or nowhere. Where a character is follows the game's <see cref="GameplaySettings"/>:
/// without schedules a character stays where a story put them; with schedules a story's move lasts for the rest of
/// the slot it was made in. It is given the day, which turns the world's time into the current slot, so the world
/// never needs to know about the day. An unknown character, location or time slot fails the read, and so does asking
/// about now in a day without slots.
/// </summary>
/// <remarks>
/// <code>
/// EXTERNAL character_name(character)
/// EXTERNAL location_of(character)
/// EXTERNAL location_of_at_time(character, slot)
/// EXTERNAL is_at(character, location)
/// EXTERNAL is_at_time(character, location, slot)
/// EXTERNAL move_character(character, location)
/// </code>
/// </remarks>
public sealed class CharacterStoryIntegration : IStoryIntegration
{
    private readonly DayConfiguration _day;

    /// <param name="day">The day to read the world's time with: the same one the game world holds.</param>
    public CharacterStoryIntegration(DayConfiguration day)
    {
        ArgumentNullException.ThrowIfNull(day);

        _day = day;
    }

    public string Name => "characters";

    public void Register(StoryRuntime runtime)
    {
        runtime.Query<string, string>("character_name", (world, character) => world.Get<Character>(character).Name);

        // Where the character is: the location id, or "" when they are nowhere.
        runtime.Query<string, string>("location_of", (world, character) => Id(Now(world, character)));
        runtime.Query<string, string, string>("location_of_at_time", (world, character, slot) =>
            Id(During(world, character, slot)));

        runtime.Query<string, string, bool>("is_at", (world, character, location) =>
            Now(world, character) == Known(world, location));
        runtime.Query<string, string, string, bool>("is_at_time", (world, character, location, slot) =>
            During(world, character, slot) == Known(world, location));

        // Moves the character to the location, or nowhere for "". With schedules, the move lasts until time moves on.
        runtime.Change<string, string>("move_character", (transaction, character, location) =>
        {
            var world = transaction.World;
            var who = Of(world, character);
            var to = location == "" ? (LocationId?)null : Known(world, location);
            return transaction.Set(who.MoveTo(to, world.Now));
        });
    }

    private LocationId? Now(GameWorld world, string character)
    {
        return Of(world, character).LocationNow(world.Now, _day.IndexAt(world.Now), FollowSchedules(world));
    }

    /// <summary>Where the character is during the slot: during the current slot, that is where they are now.</summary>
    private LocationId? During(GameWorld world, string character, string slot)
    {
        var who = Of(world, character);
        var index = IndexOf(slot);
        return index == _day.IndexAt(world.Now)
            ? who.LocationNow(world.Now, index, FollowSchedules(world))
            : who.LocationDuring(index, FollowSchedules(world));
    }

    private static bool FollowSchedules(GameWorld world) => world.Gameplay().CharactersFollowSchedules;

    private static Character Of(GameWorld world, string character) => world.Get<Character>(character);

    private static LocationId Known(GameWorld world, string location) => world.Get<Location>(location).Id;

    private int IndexOf(string slot) =>
        _day.IndexOf(new DaySlotId(slot)) ?? throw new UnknownWorldIdException(typeof(DaySlot), slot);

    private static string Id(LocationId? location) => location?.Value ?? "";
}
