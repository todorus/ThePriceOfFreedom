namespace InteractiveFiction.Options.Models;

/// <summary>
/// How loud each part of the game's sound plays: the music, the characters' voices and the bike's engine. Each volume
/// is a linear gain from 0 (silent) to 1 (as mixed).
/// </summary>
/// <param name="MusicVolume">How loud the music plays.</param>
/// <param name="VoiceVolume">How loud the characters' voices play.</param>
/// <param name="EngineVolume">How loud the bike's engine plays.</param>
public sealed record AudioOptions(
    float MusicVolume = AudioOptions.DefaultMusicVolume,
    float VoiceVolume = AudioOptions.DefaultVolume,
    float EngineVolume = AudioOptions.DefaultVolume)
{
    /// <summary>The music volume a game starts with: 70% of the mixed level.</summary>
    public const float DefaultMusicVolume = 0.7f;

    /// <summary>The voice and engine volume a game starts with: as mixed.</summary>
    public const float DefaultVolume = 1f;

    /// <summary>The quietest a volume may be: silent.</summary>
    public const float MinVolume = 0f;

    /// <summary>The loudest a volume may be: as mixed.</summary>
    public const float MaxVolume = 1f;

    public static AudioOptions Default { get; } = new();

    /// <summary>
    /// These options within their bounds: each volume between <see cref="MinVolume"/> and <see cref="MaxVolume"/>, and a
    /// volume that is not a number replaced by its default.
    /// </summary>
    public AudioOptions Clamped() => new(
        Clamp(MusicVolume, DefaultMusicVolume), Clamp(VoiceVolume, DefaultVolume), Clamp(EngineVolume, DefaultVolume));

    private static float Clamp(float volume, float fallback) =>
        float.IsNaN(volume) ? fallback : Math.Clamp(volume, MinVolume, MaxVolume);
}
