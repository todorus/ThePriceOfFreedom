#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using BlipsAndBlops.EventBus.Model;
using Godot.Collections;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Gameplay.Authoring;
using InteractiveFiction.Gameplay.Models;
using InteractiveFiction.Items.Authoring;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Time.Authoring;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.World.Authoring;

/// <summary>
/// The gameplay settings, the day, the locations, the characters, the player character and the item types of the game, authored together as a <c>.tres</c>.
/// It is the world's composition root: it decides which types the <see cref="GameWorld"/> holds and gathers every
/// feature's validation.
/// </summary>
[Tool]
[GlobalClass]
public partial class GameWorldResource : Resource
{
    private GameplaySettingsResource? _gameplay;
    private DayConfigurationResource? _day;
    private LocationRegistryResource? _locationRegistry;
    private CharacterRegistryResource? _characterRegistry;
    private CharacterResource? _playerCharacter;
    private Array<ItemTypeResource> _itemTypes = new();

    /// <summary>The rules the designer chooses for the whole game. Without one, stories alone move characters.</summary>
    [ExportCategory("World")]
    [Export]
    public GameplaySettingsResource? Gameplay
    {
        get => _gameplay;
        set
        {
            if (ReferenceEquals(_gameplay, value))
                return;
            _gameplay = value;
            EmitChanged();
        }
    }

    [Export]
    public DayConfigurationResource? Day
    {
        get => _day;
        set
        {
            if (ReferenceEquals(_day, value))
                return;
            _day = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The registry supplying every location of the game. Characters may only start or be scheduled at these, and the
    /// city map places them.
    /// </summary>
    [Export]
    public LocationRegistryResource? LocationRegistry
    {
        get => _locationRegistry;
        set
        {
            if (ReferenceEquals(_locationRegistry, value))
                return;
            _locationRegistry = value;
            EmitChanged();
        }
    }

    /// <summary>The registry supplying every character in the world and their portrait resources.</summary>
    [Export]
    public CharacterRegistryResource? CharacterRegistry
    {
        get => _characterRegistry;
        set
        {
            if (ReferenceEquals(_characterRegistry, value))
                return;
            _characterRegistry = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The character the player plays: where they are is where the player is. Pick an entry from <see cref="CharacterRegistry"/>.
    /// </summary>
    [Export]
    public CharacterResource? PlayerCharacter
    {
        get => _playerCharacter;
        set
        {
            if (ReferenceEquals(_playerCharacter, value))
                return;
            _playerCharacter = value;
            EmitChanged();
        }
    }

    /// <summary>Every item type of the game. Inventories may only hold these.</summary>
    [Export]
    public Array<ItemTypeResource> ItemTypes
    {
        get => _itemTypes;
        set
        {
            _itemTypes = value ?? new();
            EmitChanged();
        }
    }

    /// <summary>
    /// Builds the runtime world. Outside the editor every configuration warning is also pushed to the debugger;
    /// in the editor a <c>WorldValidatorNode</c> shows them instead.
    /// </summary>
    public GameWorld ToGameWorld()
    {
        var world = Build();
        if (!Engine.IsEditorHint())
        {
            foreach (var warning in Validate(world))
                GD.PushWarning($"{ResourcePath}: {warning.Message}");
        }
        return world;
    }

    /// <summary>The configuration mistakes the designer should fix, without any side effects.</summary>
    public ImmutableList<WorldWarning> Validate() => Validate(Build());

    /// <summary>Every feature's warnings about the world, plus those only the authored lists can tell.</summary>
    private ImmutableList<WorldWarning> Validate(GameWorld world) =>
        world.ValidateDay()
            .Concat(DuplicateIds())
            .Concat(world.ValidateCharacters())
            .Concat(world.ValidatePlayer())
            .Concat(world.ValidateLocations())
            .Concat(world.ValidateInventoryHolders())
            .Concat(UnassignedInventoryEntries())
            .ToImmutableList();

    /// <summary>
    /// Builds a world that holds every type the game's features use. An authored id that is already taken is
    /// skipped, so the first one is used (see <see cref="DuplicateIds"/>).
    /// </summary>
    private GameWorld Build()
    {
        var world = new GameWorld(
            typeof(GameplaySettings), typeof(DaySlot), typeof(Location), typeof(Character), typeof(ItemType), typeof(Player));
        if (Gameplay is not null)
            world = world.Set(Gameplay.ToGameplaySettings());
        world = AddNew(world, AuthoredSlots().Select(slot => slot.ToDaySlot()));
        world = AddNew(world, AuthoredLocations().Select(location => location.ToLocation()));
        world = AddNew(world, AuthoredCharacters().Select(character => character.ToCharacter()));
        world = AddNew(world, AuthoredItemTypes().Select(itemType => itemType.ToItemType()));
        if (PlayerCharacter is not null)
            world = world.Set(Player.Playing(new CharacterId(PlayerCharacter.Id ?? "")));
        return world;
    }

    private static GameWorld AddNew<T>(GameWorld world, IEnumerable<T> values) where T : IIdentifiable =>
        values.Aggregate(world, (current, value) => current.Contains<T>(value.Id) ? current : current.Set(value));

    /// <summary>
    /// Authored ids that are used more than once. The world holds one instance per id, so only the authored lists
    /// can tell.
    /// </summary>
    private IEnumerable<WorldWarning> DuplicateIds() =>
        DuplicateId.In("time slot", AuthoredSlots().Select(slot => slot.Id ?? ""))
            .Concat(DuplicateId.In("location", AuthoredLocations().Select(location => location.Id ?? "")))
            .Concat(DuplicateId.In("character", AuthoredCharacters().Select(character => character.Id ?? "")))
            .Concat(DuplicateId.In("item type", AuthoredItemTypes().Select(itemType => itemType.Id ?? "")));

    private IEnumerable<DaySlotResource> AuthoredSlots() =>
        Day?.Slots.Where(slot => slot is not null) ?? Enumerable.Empty<DaySlotResource>();

    private IEnumerable<LocationResource> AuthoredLocations() =>
        LocationRegistry?.Locations.Where(location => location is not null) ?? Enumerable.Empty<LocationResource>();

    private IEnumerable<CharacterResource> AuthoredCharacters() =>
        CharacterRegistry?.Characters.Where(character => character is not null) ?? Enumerable.Empty<CharacterResource>();

    private IEnumerable<ItemTypeResource> AuthoredItemTypes() => ItemTypes.Where(itemType => itemType is not null);

    /// <summary>
    /// Inventory entries without an item type. The runtime inventory skips them, so only the authored lists can
    /// tell they are there.
    /// </summary>
    private IEnumerable<WorldWarning> UnassignedInventoryEntries()
    {
        var owners = AuthoredLocations()
            .Select(location => (Kind: "location", location.Id, location.Inventory))
            .Concat(AuthoredCharacters()
                .Select(character => (Kind: "character", character.Id, character.Inventory)));

        foreach (var (kind, id, inventory) in owners)
        {
            for (var i = 0; i < inventory.Count; i++)
            {
                if (inventory[i]?.Item is null)
                    yield return new UnassignedInventoryEntry(kind, id ?? "", i);
            }
        }
    }
}
