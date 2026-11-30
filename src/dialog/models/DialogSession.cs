using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>Which of the two views the player uses: the dialog, or the map to pick a conversation or mission on.</summary>
public enum DialogMode
{
    /// <summary>Nothing shown yet.</summary>
    None,
    /// <summary>The dialog is shown; the map ignores the mouse.</summary>
    Dialog,
    /// <summary>The dialog is hidden; the player picks a conversation or a mission on the map.</summary>
    Map,
    /// <summary>
    /// A chapter or power shift screen is on, or has just gone: the dialog is hidden, and neither it nor the map is in
    /// use until the story shows something. The screen ends the dialogue: what the story shows after it starts a new one.
    /// </summary>
    Screen,
}

/// <summary>
/// What a dialog view owes the story it shows. The view answers a line once the player has seen it, and a choice
/// list once the player picked one; every answer carries the story's turn, and an answer the story no longer waits
/// for is never given. Each change returns a new session.
/// </summary>
/// <remarks>
/// The view takes the first story it hears from and shows only that one. A line that can continue is answered once it
/// is revealed. A line followed by choices is not answered at all: the choices are, by the position of the button
/// the player pressed, which the session turns into the story's own choice index. Map options are not shown as
/// buttons: once the view has revealed everything before them, it hands over to the map, and the option the player
/// picks there answers them. Once the story ended or failed nothing more is answered.
/// </remarks>
public sealed record DialogSession
{
    public static DialogSession Empty { get; } = new();

    /// <summary>The story shown, once one loaded.</summary>
    public string? StoryId { get; init; }

    /// <summary>Which view the player uses.</summary>
    public DialogMode Mode { get; init; } = DialogMode.None;

    /// <summary>The turn of the line that is answered once revealed; <c>null</c> when no line waits for that.</summary>
    public int? RevealTurn { get; init; }

    /// <summary>The turn of the choices on show; <c>null</c> when none are.</summary>
    public int? ChoiceTurn { get; init; }

    /// <summary>The story's index of each choice on show, in the order they are shown.</summary>
    public ImmutableList<int> ChoiceIndices { get; init; } = [];

    /// <summary>The turn of the map options waiting for the view to hand over to the map; <c>null</c> when none wait.</summary>
    public int? HandOffTurn { get; init; }

    /// <summary>The turn of the options offered on the map; <c>null</c> when none are.</summary>
    public int? MapTurn { get; init; }

    /// <summary>The map options waiting for the hand-off, or offered on the map.</summary>
    public ImmutableList<MapChoiceOption> MapOptions { get; init; } = [];

    /// <summary>The story ended or failed: nothing more is answered.</summary>
    public bool Finished { get; init; }

    /// <summary>
    /// The turn of the line shown as a screen of its own (a chapter's opening, or its power shift); <c>null</c> when no
    /// screen is on. While one is, the view shows nothing more of the story: what comes next waits for it.
    /// </summary>
    public int? ScreenTurn { get; init; }

    /// <summary>Whether the story reads on once the screen of <see cref="ScreenTurn"/> has finished.</summary>
    public bool ScreenContinues { get; init; }

    /// <summary>Whether a screen is on, so what the story shows next waits for it.</summary>
    public bool IsOnScreen => ScreenTurn is not null;

    /// <summary>
    /// Who takes part in the dialogue on show, and who speaks. Everyone leaves the stage when the dialog hands over to
    /// the map, before the journey, and when a screen comes on (a chapter's opening, or its power shift), so the
    /// dialogue that comes after opens on an empty stage.
    /// </summary>
    public DialogCast Cast { get; init; } = DialogCast.Empty;

    /// <summary>
    /// The story's directions for what it shows next, in order, still to be applied to <see cref="Cast"/>: they are,
    /// with the next line, choices or end, once the dialogue that shows it has started.
    /// </summary>
    public ImmutableList<IStoryDirection> Directions { get; init; } = [];

    /// <summary>Shows this story, unless the session already shows one.</summary>
    public DialogSession Adopt(string storyId) => StoryId is null ? this with { StoryId = storyId } : this;

    /// <summary>Whether events of this story are for this session.</summary>
    public bool Shows(string storyId) => StoryId is not null && StoryId == storyId;

    /// <summary>
    /// Whether a new dialogue starts in this session, which came from <paramref name="before"/>: the dialog comes into
    /// use, the first time, after the map (the journey) or after a screen (a chapter's opening, or its power shift).
    /// Nothing of an earlier dialogue is shown in a new one.
    /// </summary>
    public bool StartsDialogue(DialogSession before)
    {
        ArgumentNullException.ThrowIfNull(before);

        return Mode == DialogMode.Dialog && before.Mode != DialogMode.Dialog;
    }

    /// <summary>
    /// A line of <paramref name="turn"/> is being revealed, in the dialog. It is answered once revealed when
    /// <paramref name="canContinue"/>; otherwise choices or the end follow for the same turn. It is spoken by
    /// <paramref name="speaker"/>, who joins the cast if new, or is narration (<c>null</c>).
    /// </summary>
    public DialogSession OnLine(int turn, bool canContinue, CharacterId? speaker = null)
    {
        if (Finished)
            return this;

        var shown = InDialog();
        return shown with { RevealTurn = canContinue ? turn : null, Cast = shown.Cast.Speak(speaker) };
    }

    /// <summary>
    /// The line of <paramref name="turn"/> is a screen of its own, shown instead of the dialog. It ends the dialogue:
    /// everyone leaves the stage as it comes on, so nobody is left there when it has gone, and a dialog in use steps
    /// aside (<see cref="DialogMode.Screen"/>) until the story shows a line, choices or its end, which start a new
    /// dialogue (<see cref="StartsDialogue"/>); map options after the screen go straight to the map. The directions still waiting apply with the next line. In the map, or before
    /// anything was shown, the view in use stays as it is. When <paramref name="canContinue"/>, the story reads on
    /// once the screen has finished (<see cref="OnScreenFinished"/>); otherwise choices or the end follow for the
    /// same turn.
    /// </summary>
    public DialogSession OnScreen(int turn, bool canContinue) =>
        Finished
            ? this
            : this with
            {
                Mode = Mode == DialogMode.Dialog ? DialogMode.Screen : Mode,
                ScreenTurn = turn,
                ScreenContinues = canContinue,
                RevealTurn = null,
                Cast = DialogCast.Empty,
            };

    /// <summary>
    /// The screen of <paramref name="turn"/> has finished. Gives the turn to continue, if the story waits for it; a
    /// screen that is not on, or one of another turn, gives nothing and changes nothing.
    /// </summary>
    public (DialogSession Session, int? ContinueTurn) OnScreenFinished(int turn)
    {
        if (ScreenTurn != turn)
            return (this, null);

        var next = this with { ScreenTurn = null, ScreenContinues = false };
        return (next, !Finished && ScreenContinues ? turn : null);
    }

    /// <summary>
    /// The story gave these directions, in order, for what it shows next. They wait in <see cref="Directions"/> and
    /// change the cast with the next line, choices or end, after a new dialogue has started with nobody in it, so a
    /// character brought on before the first line of a dialogue stays. Only the stage directions mean anything here.
    /// </summary>
    public DialogSession OnDirections(IEnumerable<IStoryDirection> directions)
    {
        ArgumentNullException.ThrowIfNull(directions);

        return Finished ? this : this with { Directions = Directions.AddRange(directions) };
    }

    /// <summary>The line of <paramref name="turn"/> is revealed. Gives the turn to continue, if the story waits for it.</summary>
    public (DialogSession Session, int? ContinueTurn) OnLineRevealed(int turn) =>
        !Finished && RevealTurn == turn
            ? (this with { RevealTurn = null }, turn)
            : (this, null);

    /// <summary>The choices of <paramref name="turn"/> are shown in the dialog, with the story's index of each, in order.</summary>
    public DialogSession OnChoices(int turn, ImmutableList<int> indices) =>
        Finished ? this : InDialog() with { ChoiceTurn = turn, ChoiceIndices = indices };

    /// <summary>
    /// The player pressed the choice at <paramref name="position"/> of <paramref name="turn"/>. Gives the story's
    /// index of that choice, if the story waits for it; a second press, or one of older choices, gives nothing.
    /// </summary>
    public (DialogSession Session, int? ChoiceIndex) OnChoicePicked(int turn, int position) =>
        !Finished && ChoiceTurn == turn && position >= 0 && position < ChoiceIndices.Count
            ? (this with { ChoiceTurn = null, ChoiceIndices = [] }, ChoiceIndices[position])
            : (this, null);

    /// <summary>
    /// The choices of <paramref name="turn"/> are picked on the map. They wait until the view has revealed everything
    /// before them and hands over to the map (<see cref="OnHandedOff"/>).
    /// </summary>
    public DialogSession OnMapOptions(int turn, ImmutableList<MapChoiceOption> options) =>
        Finished ? this : WithoutChoices() with { HandOffTurn = turn, MapOptions = options };

    /// <summary>
    /// The view revealed everything before the map options of <paramref name="turn"/>. Gives the options to offer on
    /// the map, if they still wait; the map is then the view in use. The dialogue is over: everyone leaves the stage,
    /// before the player travels anywhere. Directions still waiting stay, for the first line after the map.
    /// </summary>
    public (DialogSession Session, ImmutableList<MapChoiceOption>? Options) OnHandedOff(int turn) =>
        !Finished && HandOffTurn == turn
            ? (this with { Mode = DialogMode.Map, HandOffTurn = null, MapTurn = turn, Cast = DialogCast.Empty }, MapOptions)
            : (this, null);

    /// <summary>
    /// The player picked the map option that is the story's choice <paramref name="index"/>, of the options of
    /// <paramref name="turn"/>. Gives the option picked, a conversation or a mission, if the story waits for it; a
    /// second pick, one of older options, or an index not offered gives nothing.
    /// </summary>
    public (DialogSession Session, MapChoiceOption? Chosen) OnMapOptionChosen(int turn, int index)
    {
        if (Finished || MapTurn != turn)
            return (this, null);

        var chosen = MapOptions.FirstOrDefault(option => option.Index == index);
        return chosen is null
            ? (this, null)
            : (this with { MapTurn = null, MapOptions = [] }, chosen);
    }

    /// <summary>The story ended or failed. The dialog shows why, so it is the view in use.</summary>
    public DialogSession OnFinished() =>
        InDialog() with { Finished = true };

    /// <summary>
    /// Without choices, in the dialog; with nobody in it yet, if the dialog was not in use (after the map or a screen
    /// the stage is empty already). The directions waiting are applied to its cast.
    /// </summary>
    private DialogSession InDialog() =>
        WithoutChoices() with
        {
            Mode = DialogMode.Dialog,
            Cast = Directions.Aggregate(
                Mode == DialogMode.Dialog ? Cast : DialogCast.Empty,
                (cast, direction) => cast.Direct(direction)),
            Directions = [],
        };

    private DialogSession WithoutChoices() =>
        this with
        {
            RevealTurn = null,
            ChoiceTurn = null,
            ChoiceIndices = [],
            HandOffTurn = null,
            MapTurn = null,
            MapOptions = [],
        };
}
