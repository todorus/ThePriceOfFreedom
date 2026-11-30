#nullable enable

using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Credits.Authoring;

/// <summary>
/// The game's credits, authored as a <c>.tres</c> (<c>content/credits/credits.tres</c>): the title, the line under it,
/// everyone who worked on the game, in the order their pages show, and the credits' track.
/// </summary>
[Tool]
[GlobalClass]
public partial class CreditsResource : Resource
{
    private string _title = "The Price of Freedom";
    private string _subtitle = "a game by";
    private Array<CreditResource> _people = new();
    private AudioStream? _music;

    /// <summary>The game's title, in large bold letters.</summary>
    [ExportCategory("Heading")]
    [Export]
    public string Title
    {
        get => _title;
        set
        {
            if (_title == value)
                return;
            _title = value;
            EmitChanged();
        }
    }

    /// <summary>The smaller line under the title.</summary>
    [Export]
    public string Subtitle
    {
        get => _subtitle;
        set
        {
            if (_subtitle == value)
                return;
            _subtitle = value;
            EmitChanged();
        }
    }

    /// <summary>Everyone who worked on the game, in the order their pages show.</summary>
    [ExportCategory("People")]
    [Export]
    public Array<CreditResource> People
    {
        get => _people;
        set
        {
            // Arrays emit unconditionally: the Inspector may write back the same, resized, instance.
            _people = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The credits' own track, which plays on the music's <c>background</c> channel while they show, crossfading from
    /// what played before. Import it with <b>Loop</b> on. Leave it empty to keep what plays.
    /// </summary>
    [ExportCategory("Music")]
    [Export]
    public AudioStream? Music
    {
        get => _music;
        set
        {
            if (ReferenceEquals(_music, value))
                return;
            _music = value;
            EmitChanged();
        }
    }

    /// <summary>The credits to show, and a warning per entry left out.</summary>
    public CreditsReading ToCredits() =>
        GameCredits.Of(Title, Subtitle, People.Select(person => person?.ToCredit()).ToList());
}
