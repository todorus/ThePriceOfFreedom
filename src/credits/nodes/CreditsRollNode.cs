#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Credits.Dto;
using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// Shows the credits a page at a time: a container of two children, the header (the title and the line under it) and
/// then the list of people, a page each. Each page fills the roll. <see cref="Start"/> holds the header, centred, for
/// <see cref="TitleHoldSeconds"/>, then moves up to each credit's page in turn, in <see cref="TransitionSeconds"/>,
/// easing in and out. As a credit comes into place it raises <see cref="CreditShownEventHandler"/>, and then
/// <see cref="PairStartedEventHandler"/> for each of its pairs in turn: each shows for its own minimum, and until
/// <see cref="OnHeard"/> tells that its sound has played, then pauses for its delay. A credit without pairs holds for
/// <see cref="CreditHoldSeconds"/>. Once the last credit is done, it raises <see cref="FinishedEventHandler"/> once.
/// Where it is, is a <see cref="CreditsReel"/>.
/// </summary>
/// <remarks>
/// It lays out only its direct children, each across its whole width: the header at its minimum height, centred on the
/// first page, and the list a page below it, as tall as all the credits' pages, so a <see cref="VBoxContainer"/> list
/// whose pages expand gives each the roll's height. Turn on <b>Clip Contents</b> so the pages are cut off at its edges.
/// In the credits screen: <c>PeopleChanged</c> → <see cref="ShowCredits"/>, <c>RollStarted</c> → <see cref="Start"/>,
/// <see cref="CreditShownEventHandler"/> → the screen's <c>OnCreditShown</c>, <see cref="PairStartedEventHandler"/> → the
/// voice's <c>PlayPair</c> and the list's <c>ShowPair</c>, the voice's <c>Heard</c> → <see cref="OnHeard"/>, and
/// <see cref="FinishedEventHandler"/> → the screen's <c>OnRollFinished</c>.
/// </remarks>
[GlobalClass]
public partial class CreditsRollNode : Container
{
    /// <summary>A credit's page has come into place (counting from 0).</summary>
    [Signal] public delegate void CreditShownEventHandler(int credit);

    /// <summary>A pair of the credit on show starts (both counting from 0): show its image and play its sound.</summary>
    [Signal] public delegate void PairStartedEventHandler(int credit, int pair);

    /// <summary>The last credit has held: the credits are over.</summary>
    [Signal] public delegate void FinishedEventHandler();

    /// <summary>How long the title holds, centred, before the first credit moves in, in seconds.</summary>
    [ExportCategory("Timing")]
    [Export(PropertyHint.Range, "0,10,0.1,or_greater")]
    public float TitleHoldSeconds { get; set; } = 2f;

    /// <summary>How long the move from one page to the next takes, in seconds; it eases in and out.</summary>
    [Export(PropertyHint.Range, "0,3,0.05,or_greater")]
    public float TransitionSeconds { get; set; } = 0.5f;

    /// <summary>How long a credit without pairs holds, in seconds. Each pair has a minimum of its own.</summary>
    [Export(PropertyHint.Range, "0,20,0.1,or_greater")]
    public float CreditHoldSeconds { get; set; } = 4f;

    private ImmutableList<ImmutableList<ReelPair>> _pairs = [];
    private CreditsReel? _reel;

    /// <summary>Where the credits are, once they started.</summary>
    public CreditsReel? Reel => _reel;

    /// <summary>The people in the credits; it needs a page for each, and times their pairs.</summary>
    public void ShowCredits(CreditsDto people)
    {
        _pairs = people.Value
            .Select(person => person.Pairs
                .Select(pair => new ReelPair(pair.Sound is not null, pair.MinimumSeconds, pair.Delay))
                .ToImmutableList())
            .ToImmutableList();
        QueueSort();
    }

    /// <summary>Starts from the title. Connect the credits screen's <c>RollStarted</c> here.</summary>
    public void Start()
    {
        _reel = CreditsReel.Start(_pairs, new ReelTiming(TitleHoldSeconds, TransitionSeconds, CreditHoldSeconds));
        QueueSort();
    }

    /// <summary>
    /// The sound of <paramref name="pair"/> of <paramref name="credit"/> (both counting from 0) has played. Connect the
    /// voice's <c>Heard</c> here.
    /// </summary>
    public void OnHeard(int credit, int pair)
    {
        if (_reel is not null)
            _reel = _reel.OnHeard(credit, pair);
    }

    public override void _Process(double delta)
    {
        if (_reel is null || _reel.Phase == ReelPhase.Over)
            return;

        // Decided before telling: a synchronous answer to PairStarted comes back before the signal returns.
        (_reel, var cue) = _reel.Advance((float)delta);
        QueueSort();
        switch (cue.Kind)
        {
            case ReelCueKind.Arrived:
                EmitSignal(SignalName.CreditShown, cue.Credit);
                if (cue.Pair >= 0)
                    EmitSignal(SignalName.PairStarted, cue.Credit, cue.Pair);
                break;
            case ReelCueKind.Pair:
                EmitSignal(SignalName.PairStarted, cue.Credit, cue.Pair);
                break;
            case ReelCueKind.Over:
                EmitSignal(SignalName.Finished);
                break;
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren)
            return;

        var (header, list) = Parts();
        var page = Size.Y;
        var scrolled = (_reel?.Position ?? 0f) * page;
        if (header is not null)
        {
            var height = header.GetCombinedMinimumSize().Y;
            FitChildInRect(header, new Rect2(0f, (page - height) / 2f - scrolled, Size.X, height));
        }
        if (list is not null)
            FitChildInRect(list, new Rect2(0f, page - scrolled, Size.X, Mathf.Max(page * _pairs.Count, list.GetCombinedMinimumSize().Y)));
    }

    private (Control? Header, Control? List) Parts()
    {
        var parts = GetChildren().OfType<Control>().Where(child => child.Visible && !child.IsSetAsTopLevel()).ToList();
        return (parts.ElementAtOrDefault(0), parts.ElementAtOrDefault(1));
    }
}
