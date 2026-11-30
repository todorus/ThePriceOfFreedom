using System;

namespace InteractiveFiction.Controls.Models;

/// <summary>
/// The input scheme the player used last. Every input event is observed, but only a different scheme is a change, so
/// the scheme is published once when the player picks up the controller, not for every stick motion.
/// </summary>
/// <param name="Latest">The scheme of the latest input; <see cref="InputScheme.Unknown"/> until there was any.</param>
public sealed record InputSchemeTracker(InputScheme Latest = InputScheme.Unknown)
{
    /// <summary>
    /// How far a stick or trigger must be pushed, from -1 to 1, to count as the player using the controller. A resting
    /// stick drifts, and a controller lying on the desk must not take the scheme from the keyboard.
    /// </summary>
    public const float AxisThreshold = 0.5f;

    /// <summary>
    /// The tracker after input of <paramref name="scheme"/>, and whether that changed the scheme.
    /// <see cref="InputScheme.Unknown"/> input changes nothing.
    /// </summary>
    public (InputSchemeTracker Next, bool Changed) Observe(InputScheme scheme) =>
        scheme == InputScheme.Unknown || scheme == Latest ? (this, false) : (this with { Latest = scheme }, true);

    /// <summary>Whether a stick or trigger at <paramref name="value"/> is pushed on purpose.</summary>
    public static bool IsDeliberateAxis(float value) => MathF.Abs(value) >= AxisThreshold;
}
