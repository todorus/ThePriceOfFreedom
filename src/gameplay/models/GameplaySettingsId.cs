namespace InteractiveFiction.Gameplay.Models;

/// <summary>
/// The id of the <see cref="GameplaySettings"/> in the game world. The world holds one instance, under
/// <see cref="GameplaySettings.TheId"/>.
/// </summary>
public readonly record struct GameplaySettingsId(string Value)
{
    public override string ToString() => Value;
}
