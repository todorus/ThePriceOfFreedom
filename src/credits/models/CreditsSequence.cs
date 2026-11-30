namespace InteractiveFiction.Credits.Models;

/// <summary>Where the credits are: hidden, fading in, rolling, fading out, or done.</summary>
public enum CreditsStage
{
    Hidden,
    Opening,
    Rolling,
    Closing,
    Done,
}

/// <summary>What the credits screen does on a step of its <see cref="CreditsSequence"/>.</summary>
public enum CreditsStep
{
    /// <summary>Nothing: the step does not belong to where the credits are.</summary>
    None,

    /// <summary>Show the screen and fade it in, with the title.</summary>
    Open,

    /// <summary>Hold the title, then show a page per person in turn.</summary>
    Roll,

    /// <summary>Fade the screen out.</summary>
    Close,

    /// <summary>The credits are over: go back to the start menu.</summary>
    Leave,
}

/// <summary>
/// The credits from the press of The End to the start menu: they fade in with the title, show a page per person, fade out,
/// and leave. Each step returns the new sequence and what to do. A step that does not belong to where the credits are
/// does nothing, so the credits open once, leave once, and a late or repeated signal changes nothing.
/// </summary>
/// <param name="Stage">Where the credits are.</param>
/// <param name="Skipped">Whether the player cut the roll short.</param>
public sealed record CreditsSequence(CreditsStage Stage, bool Skipped = false)
{
    /// <summary>The credits before The End is pressed.</summary>
    public static CreditsSequence Hidden { get; } = new(CreditsStage.Hidden);

    /// <summary>The End was pressed: fade in, unless the credits already opened.</summary>
    public (CreditsSequence, CreditsStep) Open() =>
        Stage == CreditsStage.Hidden ? (this with { Stage = CreditsStage.Opening }, CreditsStep.Open) : (this, CreditsStep.None);

    /// <summary>The fade-in is over: roll.</summary>
    public (CreditsSequence, CreditsStep) OnOpened() =>
        Stage == CreditsStage.Opening ? (this with { Stage = CreditsStage.Rolling }, CreditsStep.Roll) : (this, CreditsStep.None);

    /// <summary>The last page has held: fade out.</summary>
    public (CreditsSequence, CreditsStep) OnRolled() =>
        Stage == CreditsStage.Rolling ? (this with { Stage = CreditsStage.Closing }, CreditsStep.Close) : (this, CreditsStep.None);

    /// <summary>The player cut the roll short: fade out now. Only while the credits roll, so the press that opened them never counts.</summary>
    public (CreditsSequence, CreditsStep) Skip() =>
        Stage == CreditsStage.Rolling
            ? (this with { Stage = CreditsStage.Closing, Skipped = true }, CreditsStep.Close)
            : (this, CreditsStep.None);

    /// <summary>The fade-out is over: leave for the start menu, once.</summary>
    public (CreditsSequence, CreditsStep) OnClosed() =>
        Stage == CreditsStage.Closing ? (this with { Stage = CreditsStage.Done }, CreditsStep.Leave) : (this, CreditsStep.None);
}
