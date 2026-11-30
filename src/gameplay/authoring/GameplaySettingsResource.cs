#nullable enable

using Godot;
using InteractiveFiction.Gameplay.Models;

namespace InteractiveFiction.Gameplay.Authoring;

/// <summary>The rules the designer chooses for the whole game, authored as a <c>.tres</c>.</summary>
[Tool]
[GlobalClass]
public partial class GameplaySettingsResource : Resource
{
    private bool _charactersFollowSchedules;

    /// <summary>
    /// Off: a character is at their start location until a story moves them, and their schedule is ignored. On: a
    /// character follows their daily schedule, and a story's move lasts only for the rest of that time slot.
    /// </summary>
    [ExportCategory("Characters")]
    [Export]
    public bool CharactersFollowSchedules
    {
        get => _charactersFollowSchedules;
        set
        {
            if (_charactersFollowSchedules == value)
                return;
            _charactersFollowSchedules = value;
            EmitChanged();
        }
    }

    public GameplaySettings ToGameplaySettings() => new(GameplaySettings.TheId, CharactersFollowSchedules);
}
