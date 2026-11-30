#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Chapters.Events;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Conversations.Events;
using InteractiveFiction.Conversations.Models;
using InteractiveFiction.Dialog.Dto;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Missions.Events;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Events;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Connects a dialog view to the story it shows. It passes the story's lines, choices, end and failure on to the view
/// as signals, and answers the story when the view says a line is revealed or a choice was pressed.
/// </summary>
/// <remarks>
/// The view never sees the story's turns as anything but an id: it hands each back with its answer, and the
/// <see cref="DialogSession"/> decides whether the story still waits for that turn. So a late or repeated answer is
/// dropped, however the signals are connected. The dialog shows the first story it hears from.
/// <para>
/// Choices are read with <see cref="DialogChoices"/>. Conversations and missions are not shown as buttons: once the
/// view has revealed everything before them (<see cref="HandOffShownEventHandler"/>, answered with
/// <see cref="OnHandedOff"/>), the dialog steps aside (<see cref="ActiveChangedEventHandler"/>) and offers them on the
/// map with a <see cref="MapOptionsOfferedEvent"/>. The <see cref="MapOptionChosenEvent"/> that answers it does not
/// make the choice itself: for a conversation it publishes a <see cref="ConversationChosenEvent"/>, and for a mission
/// a <see cref="MissionChosenEvent"/>, and those make the choice once the player has been moved or the story is safe.
/// Everyone leaves the stage as the dialog steps aside (<see cref="CastChangedEventHandler"/> with nobody), so no one
/// from this dialogue is still on stage when the player arrives. A chapter or power shift screen ends the dialogue the
/// same way: the stage is cleared as it comes on, and the dialog steps aside behind it
/// (<see cref="DialogSession.OnScreen"/>); map options after the screen go straight to the map. After the map or a
/// screen, the story's next line, choices or end bring the dialog back as a new dialogue
/// (<see cref="DialogueStartedEventHandler"/>, see <see cref="DialogSession.StartsDialogue"/>), with a
/// <see cref="MapOptionsWithdrawnEvent"/>, so nothing of the dialogue before is shown. Choices that cannot be offered
/// are logged as errors and left out.
/// </para>
/// <para>
/// Lines are read with <see cref="DialogLines"/>: a prefix naming one of the world's characters makes them the
/// speaker, and is not shown. The <see cref="DialogSession"/> keeps the dialogue's cast, which the view hears about
/// with <see cref="CastChangedEventHandler"/> whenever it changes. A prefix that names no character is shown as
/// written, with a warning. The story's stage directions (<see cref="StoryDirectionsEvent"/>) change the cast too, with
/// what the story shows next (see <see cref="DialogSession.OnDirections"/>), so the view hears of one cast per line,
/// choice list or end.
/// </para>
/// <para>
/// A line's <c>#bark: &lt;id&gt;</c> tag is read with <see cref="Barks"/>: the speaker barks the bark with that id, in
/// the variation it names, if any
/// (<see cref="BarkRequestedEventHandler"/>). A bark tag that cannot be used, such as one on narration, is warned about.
/// </para>
/// </remarks>
public partial class DialogNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>
    /// A line to reveal: its text, without the speaker prefix, split into speech and narration. Answer with
    /// <see cref="OnLineRevealed"/> and the same turn once it is revealed.
    /// </summary>
    [Signal] public delegate void LineShownEventHandler(int turn, DialogLineDto line);

    /// <summary>
    /// Who takes part in the dialogue, by character id in the order they stand, left to right (by their
    /// <see cref="Character.Order"/>, and those with the same order in the order they first spoke; see
    /// <see cref="DialogCast.Arranged"/>), and who speaks the line on show
    /// (<c>""</c> for narration). Always the whole cast, so the latest one is the one to show; an empty list when the
    /// dialog hands over to the map, so a new dialogue starts with nobody.
    /// </summary>
    [Signal] public delegate void CastChangedEventHandler(string[] members, string speaker);

    /// <summary>
    /// The line of this turn barks, written on it as <c>#bark: &lt;id&gt;</c> or <c>#bark: &lt;id&gt;-&lt;variation&gt;</c>:
    /// a <see cref="BarkReading"/> with its speaker, the bark's id and the variation, if any. Raised right after
    /// <see cref="LineShownEventHandler"/> for the same turn. Needs no answer.
    /// </summary>
    [Signal] public delegate void BarkRequestedEventHandler(int turn, DialogBarkDto bark);

    /// <summary>Choices to offer, in order. Answer with <see cref="OnChoicePicked"/>, the same turn and the pressed position.</summary>
    [Signal] public delegate void ChoicesShownEventHandler(int turn, string[] texts);

    /// <summary>
    /// The choices of this turn are picked on the map. Answer with <see cref="OnHandedOff"/> and the same turn once
    /// everything shown before is revealed.
    /// </summary>
    [Signal] public delegate void HandOffShownEventHandler(int turn);

    /// <summary>
    /// Whether the dialog is the view in use; when it is not, the player picks a conversation or mission on the map,
    /// or a chapter or power shift screen is on.
    /// </summary>
    [Signal] public delegate void ActiveChangedEventHandler(bool active);

    /// <summary>
    /// A new dialogue starts: the dialog comes into use, the first time, after an option was picked on the map, or after
    /// a chapter or power shift screen. Raised before its first line, so the view can drop what the previous dialogue
    /// showed.
    /// </summary>
    [Signal] public delegate void DialogueStartedEventHandler();

    /// <summary>The story has nothing more to show.</summary>
    [Signal] public delegate void EndedEventHandler();

    /// <summary>The story stopped, for this reason.</summary>
    [Signal] public delegate void FailedEventHandler(string reason);

    private DialogSession _session = DialogSession.Empty;
    private GameWorld? _world;
    private long _revision = -1;

    // What the story read before the world arrived, to show once it has.
    private readonly System.Collections.Generic.Queue<IDomainEvent> _waiting = new();

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() => Publish(new WorldStateRequestedEvent());

    public void OnDomainEvent(DomainEventDto dto)
    {
        // The first story heard from is the one shown. Whatever event comes first: a story that binds functions can
        // read its first line while its StoryLoadedEvent is still on its way to the nodes after this one.
        if (StoryOf(dto.Value) is { } heard)
            _session = _session.Adopt(heard);

        switch (dto.Value)
        {
            case WorldStateChangedEvent state when state.Revision >= _revision:
                // Several answers can cross; only a newer world replaces the one held.
                _world = state.World;
                _revision = state.Revision;
                ShowWaiting();
                break;
            case StoryDirectionsEvent or StoryLineEvent or StoryChoicesEvent or StoryEndedEvent or StoryFailedEvent
                when StoryOf(dto.Value) is { } storyId && _session.Shows(storyId):
                // The bus delivers an event to every consumer before the next one, unless an event published while
                // it is delivered comes in between: a story can read its first line while the world it read is on
                // its way here. What the story shows waits, in order, for the answer to OnBusSetup's request. It also
                // waits while a screen is on, such as the choices that follow a power shift.
                if (_world is null || _waiting.Count > 0 || _session.IsOnScreen)
                    _waiting.Enqueue(dto.Value);
                else
                    Show(dto.Value);
                break;
            case StoryScreenFinishedEvent finished when _session.Shows(finished.StoryId):
                OnScreenFinished(finished.Turn);
                break;
            case MapOptionChosenEvent chosen when _session.Shows(chosen.StoryId):
                (_session, var option) = _session.OnMapOptionChosen(chosen.Turn, chosen.Index);
                if (option is { Choice: MissionChoice mission })
                    Publish(new MissionChosenEvent(chosen.StoryId, chosen.Turn, option.Index, mission));
                else if (option is { Choice: ConversationChoice conversation })
                    Publish(new ConversationChosenEvent(chosen.StoryId, chosen.Turn, option.Index, conversation));
                break;
        }
    }

    /// <summary>Shows what waited, in order, until a screen comes on again.</summary>
    private void ShowWaiting()
    {
        while (_world is not null && !_session.IsOnScreen && _waiting.TryDequeue(out var waited))
            Show(waited);
    }

    /// <summary>The screen of this turn is done: the story reads on, or what waited for the screen is shown.</summary>
    private void OnScreenFinished(int turn)
    {
        (_session, var continueTurn) = _session.OnScreenFinished(turn);
        if (continueTurn is { } next && _session.StoryId is { } storyId)
            Publish(new StoryContinueRequestedEvent(storyId, next));
        ShowWaiting();
    }

    /// <summary>Shows what the story read, once the world is known.</summary>
    private void Show(IDomainEvent shown)
    {
        switch (shown)
        {
            case StoryDirectionsEvent directions:
                // Applied with the line, choices or end that follow, which the story publishes right after.
                _session = _session.OnDirections(directions.Directions);
                break;
            case StoryLineEvent line:
                OnLine(line);
                break;
            case StoryChoicesEvent choices:
                OnChoices(choices);
                break;
            case StoryEndedEvent:
                Change(_session.OnFinished());
                EmitSignal(SignalName.Ended);
                break;
            case StoryFailedEvent failed:
                Change(_session.OnFinished());
                EmitSignal(SignalName.Failed, failed.Reason);
                break;
        }
    }

    /// <summary>The view revealed the line of this turn. Connect the view's <c>LineRevealed</c> here.</summary>
    public void OnLineRevealed(int turn)
    {
        (_session, var continueTurn) = _session.OnLineRevealed(turn);
        if (continueTurn is { } next && _session.StoryId is { } storyId)
            Publish(new StoryContinueRequestedEvent(storyId, next));
    }

    /// <summary>The player pressed the choice at this position. Connect the view's <c>ChoicePicked</c> here.</summary>
    public void OnChoicePicked(int turn, int position)
    {
        (_session, var index) = _session.OnChoicePicked(turn, position);
        if (index is { } choice && _session.StoryId is { } storyId)
            Publish(new StoryChoiceSelectedEvent(storyId, turn, choice));
    }

    /// <summary>
    /// The view revealed everything before the map options of this turn. Connect the view's <c>HandedOff</c> here.
    /// </summary>
    public void OnHandedOff(int turn)
    {
        var (next, options) = _session.OnHandedOff(turn);
        if (options is null || next.StoryId is not { } storyId)
        {
            _session = next;
            return;
        }

        // The dialog steps aside and everyone leaves the stage, before the journey.
        Change(next);
        Publish(new MapOptionsOfferedEvent(storyId, turn, options.Select(option => option.Option).ToImmutableList()));
    }

    private void OnLine(StoryLineEvent line)
    {
        switch (StoryScreens.Read(line.Text))
        {
            case MalformedScreen malformed:
                GD.PushError($"{nameof(DialogNode)} '{Name}', story '{line.StoryId}', turn {line.Turn}: the line cannot be shown as a screen, so it is shown as written: {malformed.Reason}");
                break;
            case { } screen:
                // Shown by the screen's own node; the story waits for it, and so does whatever comes next.
                // Everyone leaves the stage behind the screen, so nobody is left when it has gone.
                Change(_session.OnScreen(line.Turn, line.CanContinue));
                Publish(new StoryScreenShownEvent(line.StoryId, line.Turn, screen));
                return;
        }

        var reading = DialogLines.Read(line.Text, Characters(line));
        if (reading.Warning is { } warning)
            GD.PushWarning($"{nameof(DialogNode)} '{Name}', story '{line.StoryId}', turn {line.Turn}: {warning}");

        var bark = Barks.Read(reading.Line.Speaker, line.Tags);
        foreach (var unused in bark.Warnings)
            GD.PushWarning($"{nameof(DialogNode)} '{Name}', story '{line.StoryId}', turn {line.Turn}: {unused}");

        Change(_session.OnLine(line.Turn, line.CanContinue, reading.Line.Speaker));
        EmitSignal(SignalName.LineShown, line.Turn, new DialogLineDto { Value = reading.Line });
        if (bark is { Speaker: not null, Bark: not null })
            EmitSignal(SignalName.BarkRequested, line.Turn, new DialogBarkDto { Value = bark });
    }

    /// <summary>The ids of the world's characters, who can speak a line; none without a world that holds them.</summary>
    private CharacterId[] Characters(StoryLineEvent line)
    {
        if (_world is not { } world)
        {
            // Lines wait for the world, so this cannot happen.
            GD.PushError($"{nameof(DialogNode)} '{Name}' shows the line of turn {line.Turn} without a world; it has no speaker.");
            return [];
        }

        try
        {
            return world.GetAll<Character>().Select(character => character.Id).ToArray();
        }
        catch (UnsupportedWorldTypeException exception)
        {
            GD.PushError($"{nameof(DialogNode)} '{Name}' cannot tell who speaks the line of turn {line.Turn}: {exception.Message}");
            return [];
        }
    }

    private void OnChoices(StoryChoicesEvent choices)
    {
        if (_world is not { } world)
        {
            // Choices wait for the world, so this cannot happen.
            GD.PushError($"{nameof(DialogNode)} '{Name}' shows the choices of turn {choices.Turn} without a world; they are not shown.");
            return;
        }

        ChoiceOffer offer;
        try
        {
            offer = DialogChoices.Sort(choices.Choices, world);
        }
        catch (UnsupportedWorldTypeException exception)
        {
            GD.PushError($"{nameof(DialogNode)} '{Name}' cannot check the locations of turn {choices.Turn}: {exception.Message}");
            return;
        }

        foreach (var rejection in offer.Rejections)
            GD.PushError($"{nameof(DialogNode)} '{Name}', story '{choices.StoryId}', turn {choices.Turn}: {rejection}");

        if (offer.IsMap)
        {
            if (offer.MapOptions.IsEmpty)
                GD.PushError($"{nameof(DialogNode)} '{Name}', story '{choices.StoryId}', turn {choices.Turn}: no conversation or mission can be offered, so the story cannot go on.");
            _session = _session.OnMapOptions(choices.Turn, offer.MapOptions);
            EmitSignal(SignalName.HandOffShown, choices.Turn);
            return;
        }

        Change(_session.OnChoices(choices.Turn, offer.Texts.Select(option => option.Index).ToImmutableList()));
        EmitSignal(SignalName.ChoicesShown, choices.Turn, offer.Texts.Select(option => option.Text).ToArray());
    }

    /// <summary>
    /// Takes the new session, and tells the view and the map when the dialog comes back into use, then the view when
    /// the cast changed.
    /// </summary>
    private void Change(DialogSession next)
    {
        var before = _session;
        _session = next;
        Announce(before);
        if (!_session.Cast.Equals(before.Cast))
            EmitSignal(
                SignalName.CastChanged,
                Arranged(_session.Cast).Select(member => member.Value).ToArray(),
                _session.Cast.Speaker?.Value ?? "");
    }

    /// <summary>
    /// The cast's members as they stand (<see cref="DialogCast.Arranged"/>); in the order they joined if there is no
    /// world that holds characters.
    /// </summary>
    private ImmutableList<CharacterId> Arranged(DialogCast cast)
    {
        if (cast.Members.IsEmpty)
            return cast.Members;

        if (_world is not { } world)
        {
            // Lines wait for the world, so this cannot happen.
            GD.PushError($"{nameof(DialogNode)} '{Name}' shows a cast without a world; it stands in the order it joined.");
            return cast.Members;
        }

        try
        {
            return cast.Arranged(world);
        }
        catch (UnsupportedWorldTypeException exception)
        {
            GD.PushError($"{nameof(DialogNode)} '{Name}' cannot tell where the cast stands, so it stands in the order it joined: {exception.Message}");
            return cast.Members;
        }
    }

    private void Announce(DialogSession before)
    {
        if (_session.Mode == before.Mode)
            return;

        // The first time, after the map or after a screen: nothing of the dialogue before is shown.
        var started = _session.StartsDialogue(before);
        if (started)
            EmitSignal(SignalName.DialogueStarted);
        EmitSignal(SignalName.ActiveChanged, _session.Mode == DialogMode.Dialog);
        if (started && _session.StoryId is { } storyId)
            Publish(new MapOptionsWithdrawnEvent(storyId));
    }

    private static string? StoryOf(IDomainEvent? domainEvent) => domainEvent switch
    {
        StoryLoadedEvent loaded => loaded.StoryId,
        StoryDirectionsEvent directions => directions.StoryId,
        StoryLineEvent line => line.StoryId,
        StoryChoicesEvent choices => choices.StoryId,
        StoryEndedEvent ended => ended.StoryId,
        StoryFailedEvent failed => failed.StoryId,
        _ => null,
    };

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
