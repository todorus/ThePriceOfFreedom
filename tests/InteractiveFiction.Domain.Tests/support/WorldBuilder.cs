using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Gameplay.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Conversations.Models;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Domain.Tests.support;

/// <summary>Builds domain models from bare ids, naming each after its id in title case.</summary>
internal static class WorldBuilder
{
    public static DayConfiguration Day(params string[] slotIds) =>
        new(slotIds.Select(id => new DaySlot(new DaySlotId(id), Title(id))).ToImmutableList());

    public static Location Place(string id) => new(new LocationId(id), Title(id));

    public static ImmutableList<Location> Places(params string[] ids) =>
        ids.Select(Place).ToImmutableList();

    /// <summary>A character whose schedule lists a location id per slot; <c>null</c> leaves that slot empty.</summary>
    public static Character Character(string id, params string?[] schedule) =>
        new(
            new CharacterId(id),
            Title(id),
            schedule.Select(location => location is null ? (LocationId?)null : new LocationId(location)).ToImmutableList());

    /// <summary>A character without a schedule who starts at the location (<c>null</c> for nowhere).</summary>
    public static Character Resident(string id, string? location) =>
        Character(id) with { Location = location is null ? null : new LocationId(location) };

    /// <summary>
    /// A world holding every type the game uses, filled with the day's slots, the locations and the characters,
    /// in order. It has no item types; add them with <see cref="WithItemTypes"/>.
    /// </summary>
    public static GameWorld WorldOf(DayConfiguration day, ImmutableList<Location> locations, params Character[] characters) =>
        EmptyWorld()
            .SetAll(day.Slots)
            .SetAll(locations)
            .SetAll(characters);

    /// <summary>A world holding the types the game uses, without any instances.</summary>
    public static GameWorld EmptyWorld() =>
        new(typeof(GameplaySettings), typeof(DaySlot), typeof(Location), typeof(Character), typeof(ItemType), typeof(Player));

    /// <summary>The world in which the player plays the character with this id.</summary>
    public static GameWorld WithPlayer(this GameWorld world, string character) =>
        world.Set(Player.Playing(Who(character)));

    /// <summary>The world with gameplay settings in which characters follow their schedules.</summary>
    public static GameWorld WithSchedules(this GameWorld world) =>
        world.Set(new GameplaySettings(GameplaySettings.TheId, CharactersFollowSchedules: true));

    /// <summary>The world with an item type for each id, named after it.</summary>
    public static GameWorld WithItemTypes(this GameWorld world, params string[] ids) => world.SetAll(ItemTypes(ids));

    public static GameWorld SetAll<T>(this GameWorld world, IEnumerable<T> values) where T : IIdentifiable =>
        values.Aggregate(world, (current, value) => current.Set(value));

    public static ImmutableList<ItemType> ItemTypes(params string[] ids) =>
        ids.Select(id => new ItemType(Item(id), Title(id))).ToImmutableList();

    public static ItemTypeId Item(string id) => new(id);

    /// <summary>An inventory holding each item id with its amount, in order.</summary>
    public static Inventory Stock(params (string Item, int Amount)[] quantities) =>
        Inventory.Of(quantities.Select(quantity => new Quantity(Item(quantity.Item), quantity.Amount)));

    public static DaySlotId Slot(string id) => new(id);

    public static LocationId At(string id) => new(id);

    /// <summary>A mission from <paramref name="start"/> to <paramref name="destination"/>, without a time limit.</summary>
    public static MissionChoice Mission(string start, string destination, string description = "Deliver it") =>
        new(At(start), At(destination), description);

    /// <summary>A conversation at the location <paramref name="id"/>.</summary>
    public static ConversationChoice Conversation(string id, string description = "Talk") => new(At(id), description);

    public static CharacterId Who(string id) => new(id);

    private static string Title(string id) => char.ToUpperInvariant(id[0]) + id[1..];
}
