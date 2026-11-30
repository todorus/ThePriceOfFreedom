#nullable enable

using BlipsAndBlops.Util;
using Godot;
using Godot.Collections;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Characters.Authoring;

/// <summary>The world’s character membership and portrait lookup, persisted as authored resources for exported builds.</summary>
[Tool]
[GlobalClass]
public partial class CharacterRegistryResource : Resource
{
    private Array<CharacterResource> _characters = new();

    [ExportCategory("Registry")]
    [Export]
    public Array<CharacterResource> Characters
    {
        get => _characters;
        set
        {
            _characters = value ?? new();
            EmitChanged();
        }
    }

    [ExportToolButton("Collect character resources", Icon = "Reload")]
    public Callable CollectButton => Callable.From(Collect);

    public CharacterResource? GetCharacter(CharacterId id) => GetCharacter(id.Value);

    public CharacterResource? GetCharacter(string id)
    {
        foreach (var character in Characters)
            if (character is not null && character.Id == id)
                return character;
        return null;
    }

    private void Collect()
    {
        if (!Engine.IsEditorHint())
            return;

        var found = ResourceCollector.Collect<CharacterResource>("res://", character => character.Id, out var error);
        if (found is null)
        {
            GD.PushError($"{error} Character registry was not replaced.");
            return;
        }
        Characters = found;
        var saved = ResourceCollector.SaveIfStandalone(this);
        if (saved != Error.Ok)
            GD.PushError($"Could not save character registry: {saved}.");
    }
}
