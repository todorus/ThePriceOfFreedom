#nullable enable

using Godot;

namespace InteractiveFiction.Characters.Authoring;

/// <summary>
/// How a character looks: the sprites the game shows of them, authored as part of their
/// <see cref="CharacterResource"/>. Presentation data only; never copied into the domain character.
/// </summary>
[Tool]
[GlobalClass]
public partial class CharacterRepresentationResource : Resource
{
    private Texture2D? _head;
    private Texture2D? _full;

    /// <summary>The face, cut out in a circle above the character's location on the city map.</summary>
    [ExportCategory("Sprites")]
    [Export]
    public Texture2D? Head
    {
        get => _head;
        set
        {
            if (ReferenceEquals(_head, value))
                return;
            _head = value;
            EmitChanged();
        }
    }

    /// <summary>The whole character, standing in the row of a conversation's cast.</summary>
    [Export]
    public Texture2D? Full
    {
        get => _full;
        set
        {
            if (ReferenceEquals(_full, value))
                return;
            _full = value;
            EmitChanged();
        }
    }
}
