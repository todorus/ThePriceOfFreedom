#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Items.Authoring;
using InteractiveFiction.World.Authoring;

namespace InteractiveFiction.World.Nodes;

/// <summary>
/// Shows the designer what is wrong with a <see cref="GameWorldResource"/>, as configuration warnings on this
/// node in the scene tree (e.g. a character without a start location). It watches every resource in the world, since
/// <c>Changed</c> does not bubble, so the warnings follow edits to the gameplay settings, the day, the location
/// registry and its locations, the character registry and its characters, the player character, inventories and item types. It has no runtime behaviour.
/// </summary>
[Tool]
public partial class WorldValidatorNode : Node
{
    private GameWorldResource? _world;
    private readonly HashSet<Resource> _watched = new();

    [Export]
    public GameWorldResource? World
    {
        get => _world;
        set
        {
            if (ReferenceEquals(_world, value))
                return;
            _world = value;
            Rewatch();
        }
    }

    public override void _EnterTree() => Rewatch();

    public override void _ExitTree() => Unwatch();

    public override string[] _GetConfigurationWarnings()
    {
        if (_world is null)
            return ["Assign a GameWorldResource to validate."];

        return _world.Validate().Select(warning => warning.Message).ToArray();
    }

    private void OnWatchedChanged() => Rewatch();

    /// <summary>Re-walks the world, since an edit can add or replace nested resources, and refreshes the warnings.</summary>
    private void Rewatch()
    {
        Unwatch();
        if (IsInsideTree() && _world is not null)
        {
            foreach (var resource in Walk(_world))
            {
                if (_watched.Add(resource))
                    resource.Changed += OnWatchedChanged;
            }
        }
        UpdateConfigurationWarnings();
    }

    private void Unwatch()
    {
        foreach (var resource in _watched)
        {
            if (IsInstanceValid(resource))
                resource.Changed -= OnWatchedChanged;
        }
        _watched.Clear();
    }

    private static IEnumerable<Resource> Walk(GameWorldResource world)
    {
        yield return world;

        if (world.Gameplay is { } gameplay)
            yield return gameplay;

        if (world.Day is { } day)
        {
            yield return day;
            foreach (var slot in day.Slots.Where(slot => slot is not null))
                yield return slot;
        }

        if (world.LocationRegistry is { } locations)
        {
            yield return locations;
            foreach (var location in locations.Locations.Where(location => location is not null))
            {
                yield return location;
                foreach (var resource in Inventory(location.Inventory))
                    yield return resource;
            }
        }

        if (world.CharacterRegistry is { } registry)
        {
            yield return registry;
            foreach (var character in registry.Characters.Where(character => character is not null))
            {
                yield return character;
                if (character.StartLocation is { } start)
                    yield return start;
                foreach (var location in Schedule(character))
                    yield return location;
                foreach (var resource in Inventory(character.Inventory))
                    yield return resource;
            }
        }

        // The player character is usually one of the characters too; the set of watched resources skips repeats.
        if (world.PlayerCharacter is { } player)
            yield return player;

        foreach (var itemType in world.ItemTypes.Where(itemType => itemType is not null))
            yield return itemType;
    }

    /// <summary>Every entry of an inventory and the item type it holds.</summary>
    private static IEnumerable<Resource> Inventory(IEnumerable<QuantityResource> entries)
    {
        foreach (var entry in entries.Where(entry => entry is not null))
        {
            yield return entry;
            if (entry.Item is { } item)
                yield return item;
        }
    }

    private static IEnumerable<Resource> Schedule(CharacterResource character) =>
        character.Schedule.Where(location => location is not null);
}
