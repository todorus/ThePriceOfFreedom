namespace InteractiveFiction.Options.Models;

/// <summary>
/// The options the player chooses for the whole game. Each group of options is its own record, mirroring the
/// categories of <c>GameOptionsResource</c>, so a new group is added beside <see cref="Text"/> and <see cref="Audio"/>
/// without touching the others.
/// </summary>
/// <param name="Text">How fast the story's text appears.</param>
public sealed record GameOptions(TextOptions Text)
{
    public static GameOptions Default { get; } = new(TextOptions.Default);

    /// <summary>How loud the music, the voices and the engine play.</summary>
    public AudioOptions Audio { get; init; } = AudioOptions.Default;

    /// <summary>These options with every group within its bounds.</summary>
    public GameOptions Clamped() => this with { Text = Text.Clamped(), Audio = Audio.Clamped() };
}
