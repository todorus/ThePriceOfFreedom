#nullable enable

using BlipsAndBlops.Util;
using Godot;
using Godot.Collections;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Authoring;

/// <summary>
/// Every location of the game, in one place: the world's locations, and the locations the city map editor can
/// place. Refresh it with <b>Collect location resources</b> after adding a location; exported builds read the saved
/// list.
/// </summary>
[Tool]
[GlobalClass]
public partial class LocationRegistryResource : Resource
{
    private Array<LocationResource> _locations = new();

    [ExportCategory("Registry")]
    [Export]
    public Array<LocationResource> Locations
    {
        get => _locations;
        set
        {
            _locations = value ?? new();
            EmitChanged();
        }
    }

    [ExportToolButton("Collect location resources", Icon = "Reload")]
    public Callable CollectButton => Callable.From(Collect);

    public LocationResource? GetLocation(LocationId id) => GetLocation(id.Value);

    public LocationResource? GetLocation(string id)
    {
        foreach (var location in Locations)
            if (location is not null && location.Id == id)
                return location;
        return null;
    }

    private void Collect()
    {
        if (!Engine.IsEditorHint())
            return;

        var found = ResourceCollector.Collect<LocationResource>("res://", location => location.Id, out var error);
        if (found is null)
        {
            GD.PushError($"{error} Location registry was not replaced.");
            return;
        }
        Locations = found;
        var saved = ResourceCollector.SaveIfStandalone(this);
        if (saved != Error.Ok)
            GD.PushError($"Could not save location registry: {saved}.");
    }
}
