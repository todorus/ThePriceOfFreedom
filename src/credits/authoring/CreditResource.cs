#nullable enable

using Godot;
using Godot.Collections;
using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Credits.Authoring;

/// <summary>
/// One person in the credits: what they did and who they are, and the pairs of an image and a sound their page shows
/// and plays in turn, such as a line each character they voiced speaks.
/// </summary>
[Tool]
[GlobalClass]
public partial class CreditResource : Resource
{
    private string _role = "";
    private string _name = "";
    private Array<CreditPairResource> _pairs = new();

    /// <summary>What they did, such as <c>Writing</c>; shown in bold above the name. Leave it empty for a name alone.</summary>
    [ExportCategory("Credit")]
    [Export]
    public string Role
    {
        get => _role;
        set
        {
            if (_role == value)
                return;
            _role = value;
            EmitChanged();
        }
    }

    /// <summary>Who they are; an entry without a name is left out.</summary>
    [Export]
    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;
            _name = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// What their page shows and plays once it is in place, in turn: each an image, a sound, or both, with the least
    /// time it shows and the pause after it. Leave it empty for the text alone.
    /// </summary>
    [ExportCategory("Pairs")]
    [Export]
    public Array<CreditPairResource> Pairs
    {
        get => _pairs;
        set
        {
            // Arrays emit unconditionally: the Inspector may write back the same, resized, instance.
            _pairs = value ?? new();
            EmitChanged();
        }
    }

    public Credit ToCredit() => new(Role, Name);
}
