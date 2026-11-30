namespace InteractiveFiction.Options.Models;

/// <summary>
/// How fast the story's text appears: the speed of the reveal that sweeps down each paragraph, as the player reads,
/// and while they hold the advance to fast-forward. Both are in pixels per second of the sweep.
/// </summary>
/// <param name="RevealSpeed">How fast a paragraph is revealed as the player reads.</param>
/// <param name="FastForwardSpeed">How fast a paragraph is revealed while the player holds the advance.</param>
public sealed record TextOptions(float RevealSpeed = TextOptions.DefaultRevealSpeed, float FastForwardSpeed = TextOptions.DefaultFastForwardSpeed)
{
    /// <summary>The reveal speed a game starts with, in pixels per second.</summary>
    public const float DefaultRevealSpeed = 90f;

    /// <summary>The fast-forward speed a game starts with, in pixels per second.</summary>
    public const float DefaultFastForwardSpeed = 720f;

    /// <summary>The slowest either speed may be, in pixels per second.</summary>
    public const float MinSpeed = 10f;

    /// <summary>The fastest either speed may be, in pixels per second.</summary>
    public const float MaxSpeed = 5000f;

    public static TextOptions Default { get; } = new();

    /// <summary>
    /// These options within their bounds: each speed between <see cref="MinSpeed"/> and <see cref="MaxSpeed"/>, a
    /// speed that is not a number replaced by its default, and the fast-forward never slower than the reveal.
    /// </summary>
    public TextOptions Clamped()
    {
        var reveal = Clamp(RevealSpeed, DefaultRevealSpeed);
        var fastForward = MathF.Max(reveal, Clamp(FastForwardSpeed, DefaultFastForwardSpeed));
        return this with { RevealSpeed = reveal, FastForwardSpeed = fastForward };
    }

    /// <summary>
    /// How much shorter the pauses between paragraphs and the fades of the choices are while fast-forwarding: the
    /// reveal speed as a share of the fast-forward speed, so a faster fast-forward also hurries them. At most 1.
    /// </summary>
    public float FastForwardTimeScale
    {
        get
        {
            var clamped = Clamped();
            return clamped.RevealSpeed / clamped.FastForwardSpeed;
        }
    }

    private static float Clamp(float speed, float fallback) =>
        float.IsNaN(speed) ? fallback : Math.Clamp(speed, MinSpeed, MaxSpeed);
}
