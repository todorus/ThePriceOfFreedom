using InteractiveFiction.World.Models;

namespace InteractiveFiction.Gameplay.Models;

/// <summary>What the gameplay feature reads from the <see cref="GameWorld"/>. The world must hold <see cref="GameplaySettings"/>.</summary>
public static class GameplayWorldExtensions
{
    /// <summary>The game's settings, or <see cref="GameplaySettings.Default"/> when the designer gave none.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="GameplaySettings"/>.</exception>
    public static GameplaySettings Gameplay(this GameWorld world) =>
        world.Contains<GameplaySettings>(GameplaySettings.TheId.Value)
            ? world.Get<GameplaySettings>(GameplaySettings.TheId.Value)
            : GameplaySettings.Default;
}
