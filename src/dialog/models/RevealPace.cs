using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>How the dialog column paces what it shows.</summary>
public enum PaceMode
{
    /// <summary>At the player's reading speed.</summary>
    Normal,
    /// <summary>The player holds the advance: at the fast-forward speed, with shorter pauses and fades.</summary>
    FastForward,
    /// <summary>
    /// A debug skip: everything at once, with no pauses, picking the first of any choice, until the story offers
    /// options on the map or ends.
    /// </summary>
    Skip,
}

/// <summary>
/// The pace of the dialog column: the player's text options, whether they hold the advance, and whether a debug skip
/// runs. Each change returns a new pace.
/// </summary>
/// <remarks>
/// A skip outranks the hold: holding or letting go during a skip changes nothing until the skip is over, and the pace
/// then follows the advance as it is held at that moment.
/// </remarks>
public sealed record RevealPace
{
    public static RevealPace Normal { get; } = new();

    /// <summary>The player's text options, always within their bounds.</summary>
    public TextOptions Text { get; private init; } = TextOptions.Default;

    /// <summary>Whether the player holds the advance.</summary>
    public bool Held { get; private init; }

    /// <summary>Whether a debug skip runs.</summary>
    public bool Skipping { get; private init; }

    public PaceMode Mode => Skipping ? PaceMode.Skip : Held ? PaceMode.FastForward : PaceMode.Normal;

    /// <summary>Whether a paragraph is revealed at once, in place of being swept down.</summary>
    public bool Instant => Skipping;

    /// <summary>How fast a paragraph is swept down, in pixels per second.</summary>
    public float Speed => Mode == PaceMode.FastForward ? Text.FastForwardSpeed : Text.RevealSpeed;

    /// <summary>
    /// What the pauses between paragraphs and the fades of the choices are multiplied by: 1 as the player reads,
    /// shorter while they fast-forward, and 0 during a skip.
    /// </summary>
    public float TimeScale => Mode switch
    {
        PaceMode.Skip => 0f,
        PaceMode.FastForward => Text.FastForwardTimeScale,
        _ => 1f,
    };

    /// <summary>Whether the first of any choice is picked as it is shown.</summary>
    public bool AutoPick => Skipping;

    /// <summary>
    /// Whether choices that appear wait to take the focus: while the advance is held, so the press that is fast-forwarding
    /// cannot also press the button that appears under it.
    /// </summary>
    public bool HoldsFocus => Mode == PaceMode.FastForward;

    /// <summary>The pace with these text options, brought within their bounds.</summary>
    public RevealPace WithText(TextOptions text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return this with { Text = text.Clamped() };
    }

    /// <summary>The pace while the advance is held, or once it is let go.</summary>
    public RevealPace Hold(bool held) => this with { Held = held };

    /// <summary>The pace once a debug skip starts.</summary>
    public RevealPace StartSkip() => this with { Skipping = true };

    /// <summary>
    /// The pace once the skip is over: the story offers options on the map, or ends, or the dialogue is cleared.
    /// </summary>
    public RevealPace StopSkip() => this with { Skipping = false };
}
