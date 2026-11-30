namespace InteractiveFiction.Dialog.Models;

/// <summary>What a change of the advance press asks of the dialog.</summary>
public enum AdvanceSignal
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>Finish what is being shown now: the paragraph being revealed, the pause after it, or the choices' fade.</summary>
    Hurry,
    /// <summary>The press is held: fast-forward from now on.</summary>
    FastForwardStarted,
    /// <summary>The held press is let go: back to the reading speed.</summary>
    FastForwardStopped,
}

/// <summary>
/// Tells a tap of the advance from a hold. A press hurries what is being shown at once. Held for
/// <see cref="HoldDelay"/> it starts fast-forwarding, which lasts until it is let go. Each change returns the new
/// press and what it asks of the dialog.
/// </summary>
/// <remarks>
/// The advance is one press whatever gives it (a key, a mouse button, a controller button): a second press while
/// one is down is not a new one, and letting go of either ends it. Time is in seconds, from any clock, as long as it
/// is the same one throughout.
/// </remarks>
public sealed record AdvancePress
{
    /// <summary>How long a press is held before it fast-forwards, in seconds.</summary>
    public const double DefaultHoldDelay = 0.3;

    public static AdvancePress Released { get; } = new();

    /// <summary>How long a press is held before it fast-forwards, in seconds.</summary>
    public double HoldDelay { get; init; } = DefaultHoldDelay;

    /// <summary>When the press that is down began; <c>null</c> when nothing is pressed.</summary>
    public double? PressedAt { get; private init; }

    /// <summary>Whether the press that is down is held long enough to fast-forward.</summary>
    public bool Holding { get; private init; }

    /// <summary>The advance is pressed at <paramref name="now"/>.</summary>
    public (AdvancePress Press, AdvanceSignal Signal) Press(double now) =>
        PressedAt is not null
            ? (this, AdvanceSignal.None)
            : (this with { PressedAt = now, Holding = false }, AdvanceSignal.Hurry);

    /// <summary>The time is <paramref name="now"/>: a press held for <see cref="HoldDelay"/> starts fast-forwarding, once.</summary>
    public (AdvancePress Press, AdvanceSignal Signal) Tick(double now) =>
        PressedAt is { } pressedAt && !Holding && now - pressedAt >= HoldDelay
            ? (this with { Holding = true }, AdvanceSignal.FastForwardStarted)
            : (this, AdvanceSignal.None);

    /// <summary>The advance is let go, or can no longer be used: a hold stops fast-forwarding.</summary>
    public (AdvancePress Press, AdvanceSignal Signal) Release() =>
        (this with { PressedAt = null, Holding = false }, Holding ? AdvanceSignal.FastForwardStopped : AdvanceSignal.None);
}
