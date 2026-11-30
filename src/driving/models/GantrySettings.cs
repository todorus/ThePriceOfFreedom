namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How often <see cref="GantryLayout"/> spans the highway with a sign gantry, in metres. The same settings on the same
/// drive always give the same gantries.
/// </summary>
public sealed record GantrySettings
{
    /// <summary>Picks one set of gantries, and their signs, out of every set these settings can give.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>The distance from one gantry to the next, before jitter.</summary>
    public float Spacing { get; init; } = 400f;

    /// <summary>How much the distance to the next gantry strays, as a fraction: 0.4 is ±40%.</summary>
    public float SpacingJitter { get; init; } = 0.4f;

    /// <summary>How far either way of where the bike starts no gantry stands, so the bike never starts against one.</summary>
    public float StartClearance { get; init; } = 150f;

    /// <summary>How far in from either end of the highway the first and last gantry stand at least.</summary>
    public float EndMargin { get; init; } = 20f;

    /// <summary>These settings with every value in a range the gantries can be laid out with.</summary>
    public GantrySettings Sanitized() => this with
    {
        Spacing = MathF.Max(Spacing, 10),
        SpacingJitter = Math.Clamp(SpacingJitter, 0, 0.9f),
        StartClearance = MathF.Max(StartClearance, 0),
        EndMargin = MathF.Max(EndMargin, 0),
    };
}
