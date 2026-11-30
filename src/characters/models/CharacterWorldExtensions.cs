using System.Collections.Immutable;
using InteractiveFiction.Gameplay.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// What the characters feature reads from the <see cref="GameWorld"/>: who is where at which time of day, by the
/// game's <see cref="GameplaySettings"/>, and which of them the player plays. The world must hold
/// <see cref="GameplaySettings"/>, <see cref="Character"/>, <see cref="Location"/>, <see cref="DaySlot"/> and
/// <see cref="ItemType"/>, and <see cref="Player"/> for the player's queries.
/// Every query works by id, as writers reference them in scripts, and an unknown id throws
/// <see cref="UnknownWorldIdException"/>.
/// </summary>
public static class CharacterWorldExtensions
{
    /// <summary>
    /// Where the character is during the slot unless a story moves them in it (see
    /// <see cref="Character.LocationDuring"/>), or <c>null</c> if nowhere.
    /// </summary>
    /// <exception cref="UnknownWorldIdException">The character or the slot is not part of the world.</exception>
    public static LocationId? LocationOf(this GameWorld world, CharacterId character, DaySlotId slot)
    {
        var index = SlotIndex(world, slot);
        return world.Get<Character>(character.Value).LocationDuring(index, FollowSchedules(world));
    }

    /// <summary>
    /// Where the character is now, at the world's time (see <see cref="Character.LocationNow"/>), or <c>null</c> if
    /// nowhere. Without schedules that is where they started or a story last moved them, whatever the day.
    /// </summary>
    /// <exception cref="UnknownWorldIdException">The character is not part of the world.</exception>
    /// <exception cref="InvalidOperationException">Characters follow schedules, but the day has no time slots.</exception>
    public static LocationId? LocationNow(this GameWorld world, CharacterId character)
    {
        var who = world.Get<Character>(character.Value);
        var followSchedules = FollowSchedules(world);
        var index = followSchedules ? world.Day().IndexAt(world.Now) : 0;
        return who.LocationNow(world.Now, index, followSchedules);
    }

    /// <summary>The character the player plays, or <c>null</c> when the world names none.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="Player"/>.</exception>
    /// <exception cref="UnknownWorldIdException">The player character is not one of the world's characters.</exception>
    public static Character? PlayerCharacter(this GameWorld world) =>
        world.Contains<Player>(Player.TheId.Value)
            ? world.Get<Character>(world.Get<Player>(Player.TheId.Value).Character.Value)
            : null;

    /// <summary>
    /// The player character moved to <paramref name="location"/> now, for the caller to set in the world; <c>null</c>
    /// when the world names no player character. A story can move them on in the same time slot, as with any move.
    /// </summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="Player"/>.</exception>
    /// <exception cref="UnknownWorldIdException">The player character or the location is not part of the world.</exception>
    public static Character? MovePlayer(this GameWorld world, LocationId location)
    {
        if (world.PlayerCharacter() is not { } player)
            return null;
        if (!world.Contains<Location>(location.Value))
            throw new UnknownWorldIdException(typeof(Location), location.Value);
        return player.MoveTo(location, world.Now);
    }

    /// <summary>Whether the world names a player character, and whether it is one of the world's characters.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="Player"/> or <see cref="Character"/>.</exception>
    public static IEnumerable<WorldWarning> ValidatePlayer(this GameWorld world)
    {
        if (!world.Contains<Player>(Player.TheId.Value))
            return [new NoPlayerCharacter()];

        var character = world.Get<Player>(Player.TheId.Value).Character;
        return world.Contains<Character>(character.Value) ? [] : [new UnknownPlayerCharacter(character)];
    }

    /// <summary>
    /// Every character at the location during the slot unless a story moves them in it, in configuration order.
    /// </summary>
    /// <exception cref="UnknownWorldIdException">The location or the slot is not part of the world.</exception>
    public static ImmutableList<Character> CharactersAt(this GameWorld world, LocationId location, DaySlotId slot)
    {
        var index = SlotIndex(world, slot);
        world.Get<Location>(location.Value);
        var followSchedules = FollowSchedules(world);

        return world.GetAll<Character>()
            .Where(character => character.LocationDuring(index, followSchedules) == location)
            .ToImmutableList();
    }

    /// <summary>
    /// The location, schedule and inventory mistakes of every character that the designer should know about. Schedules
    /// are only checked when characters follow them, and a missing start location only matters when they do not.
    /// </summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold a type this needs.</exception>
    public static IEnumerable<WorldWarning> ValidateCharacters(this GameWorld world)
    {
        var slots = world.Day().Count;
        var followSchedules = FollowSchedules(world);
        var warnings = ImmutableList.CreateBuilder<WorldWarning>();
        var characters = world.GetAll<Character>();

        foreach (var character in characters)
        {
            if (character.Location is { } start)
            {
                if (!world.Contains<Location>(start.Value))
                    warnings.Add(new UnknownStartLocation(character.Id, start));
            }
            else if (!followSchedules)
            {
                warnings.Add(new NoStartLocation(character.Id));
            }

            if (!followSchedules)
                continue;

            var scheduled = character.Schedule.Count;
            if (scheduled == 0)
                warnings.Add(new EmptySchedule(character.Id));
            else if (scheduled < slots)
                warnings.Add(new ScheduleTooShort(character.Id, scheduled, slots));
            else if (scheduled > slots)
                warnings.Add(new ScheduleTooLong(character.Id, scheduled, slots));

            for (var i = 0; i < scheduled; i++)
            {
                if (character.Schedule[i] is not { } location)
                    warnings.Add(new UnassignedScheduleEntry(character.Id, i));
                else if (!world.Contains<Location>(location.Value))
                    warnings.Add(new UnknownLocation(character.Id, i, location));
            }
        }

        foreach (var character in characters)
            warnings.AddRange(world.UnknownItemTypes("character", character.Id.Value, character.Inventory));

        return warnings.ToImmutable();
    }

    private static bool FollowSchedules(GameWorld world) => world.Gameplay().CharactersFollowSchedules;

    private static int SlotIndex(GameWorld world, DaySlotId slot) =>
        world.Day().IndexOf(slot) ?? throw new UnknownWorldIdException(typeof(DaySlot), slot.Value);
}
