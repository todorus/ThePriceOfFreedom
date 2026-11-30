#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Story.Nodes;

/// <summary>
/// Plays one ink story against the game world. Once the bus is set up it asks for the latest world, loads the
/// story and publishes it as a <see cref="StoryLoadedEvent"/>, so every feature's <see cref="StoryIntegrationNode"/>
/// binds its functions. Once nothing the story calls is missing, it reads the first line.
/// </summary>
/// <remarks>
/// It first asks the story service (<see cref="StoryServiceNode"/>) for its source. A node that
/// <see cref="PlaysImportedStory"/> plays the story a writer imported in place of <see cref="StoryPath"/>. Whatever
/// it plays, it goes on from where that story was suspended, if the service holds it suspended. It loads once both
/// the world and the service have answered, in either order.
/// </remarks>
/// <remarks>
/// A <see cref="StorySuspendRequestedEvent"/> for the choices on show makes the choice and suspends the story instead
/// of reading on: the node hands its saved state over with a <see cref="StorySuspendedEvent"/> and reads no more, so
/// the scene can go and the story go on in the next scene that plays it (see the ink integration docs).
/// </remarks>
/// <remarks>
/// A <see cref="StorySnapshotRequestedEvent"/> for the choices on show is answered with the story's state and the world,
/// without choosing, such as for a save game; restored like a suspended story, it offers the same choices again.
/// </remarks>
/// <remarks>
/// Each read is one transaction (see <see cref="StoryRuntime.Read"/>). A read that changed the world is committed
/// with a <see cref="WorldChangeRequestedEvent"/>, and its line is published only once the world state's owner has
/// answered with the new world. The next read therefore always starts from a world that holds the previous one's
/// changes. Every line, choice list and ending carries the turn it belongs to. Continue and choice requests for any
/// other turn are ignored.
/// <para>
/// The directions reads give (<see cref="IStoryDirection"/>) are kept until the story next shows something, also
/// across reads that only ran logic, and are published as one <see cref="StoryDirectionsEvent"/> just before it.
/// </para>
/// </remarks>
public partial class StoryNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private enum Phase
    {
        /// <summary>Waiting for the bus to set it up. A world that arrives now is kept, but nothing loads yet.</summary>
        WaitingForBus,
        /// <summary>Waiting for the first world state and, if asked for, the imported story.</summary>
        WaitingForWorld,
        /// <summary>Loaded and published; waiting for integrations to bind every function it calls.</summary>
        Binding,
        /// <summary>A read's changes were sent to the world; waiting for the answer.</summary>
        Committing,
        /// <summary>A line or choices are out; waiting for the player.</summary>
        AwaitingInput,
        /// <summary>The story made a choice and was handed to the story service; it reads no more here.</summary>
        Suspended,
        Ended,
        Failed,
    }

    /// <summary>The story to play: the <c>.ink.json</c> that inky exports (File > Export to JSON).</summary>
    [Export(PropertyHint.File, "*.json")] public string StoryPath { get; set; } = "";

    /// <summary>
    /// Whether a story a writer imported from the start menu plays here in place of <see cref="StoryPath"/>, which
    /// then is the placeholder played when nothing was imported.
    /// </summary>
    [Export] public bool PlaysImportedStory { get; set; }

    private Phase _phase = Phase.WaitingForBus;
    private StoryRuntime? _runtime;
    private GameWorld? _world;
    private long _revision = -1;
    private int _turn;

    // The story service's answer: the request still waiting for it, the imported story it named, if any, and the
    // suspended story to go on from, if any.
    private string? _sourceRequest;
    private ImportedStory? _imported;
    private SuspendedStory? _suspended;

    // The read whose changes are being committed, and the request id the world will answer with.
    private StoryRead? _committing;
    private string? _commitRequest;

    // The directions read since the story last showed something, in order.
    private ImmutableList<IStoryDirection> _directions = [];

    public event Action<DomainEventDto>? EmitDomainEvent;

    private string StoryId => _imported?.Id ?? StoryPath;

    public void OnBusSetup()
    {
        if (!PlaysImportedStory && string.IsNullOrEmpty(StoryPath))
        {
            Fail($"{nameof(StoryNode)} '{Name}' has no {nameof(StoryPath)}.");
            return;
        }

        // Waiting before asking: the service and the world may answer before Publish returns.
        _phase = Phase.WaitingForWorld;
        _sourceRequest = Guid.NewGuid().ToString();
        Publish(new StorySourceRequestedEvent(_sourceRequest));
        Publish(new WorldStateRequestedEvent());
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case WorldStateChangedEvent state:
                OnWorldState(state);
                break;
            case StorySourceAnsweredEvent answer when _phase == Phase.WaitingForWorld && answer.RequestId == _sourceRequest:
                OnSource(answer);
                break;
            case WorldChangeRejectedEvent rejected when _phase == Phase.Committing && rejected.RequestId == _commitRequest:
                Fail($"The world rejected the changes of turn {_turn}: {rejected.Reason}");
                break;
            case StoryIntegrationRegisteredEvent registered when _phase == Phase.Binding && registered.StoryId == StoryId:
                StartIfBound();
                break;
            case StoryContinueRequestedEvent next when IsAwaiting(next.StoryId, next.Turn):
                if (_runtime!.CanContinue)
                    ReadNext();
                break;
            case StoryChoiceSelectedEvent chosen when IsAwaiting(chosen.StoryId, chosen.Turn):
                Choose(chosen.Index);
                break;
            case StorySuspendRequestedEvent suspend when suspend.StoryId == StoryId:
                Suspend(suspend);
                break;
            case StorySnapshotRequestedEvent snapshot when snapshot.StoryId == StoryId:
                Snapshot(snapshot);
                break;
            case StoryVariablesReadRequestedEvent read when read.StoryId == StoryId:
                ReadVariables(read);
                break;
            case StoryVariablesWriteRequestedEvent write when write.StoryId == StoryId:
                WriteVariables(write);
                break;
        }
    }

    /// <summary>Answers with the value of every variable asked for; <c>null</c> for one the story does not declare.</summary>
    private void ReadVariables(StoryVariablesReadRequestedEvent request)
    {
        var values = ImmutableDictionary.CreateBuilder<string, object?>(StringComparer.Ordinal);
        foreach (var name in request.Names)
            values[name] = string.IsNullOrEmpty(name) ? null : _runtime?.Variable(name);
        Publish(new StoryVariablesReadEvent(request.RequestId, StoryId, values.ToImmutable()));
    }

    /// <summary>
    /// Sets every value asked for, or none: only while the story waits for the player, and only variables it declares.
    /// Answers exactly once.
    /// </summary>
    private void WriteVariables(StoryVariablesWriteRequestedEvent request)
    {
        string? reason = null;
        if (_runtime is null || _phase != Phase.AwaitingInput)
            reason = $"the story is not waiting for the player (it is {_phase}).";
        else if (request.Values.Keys.FirstOrDefault(name => string.IsNullOrEmpty(name) || _runtime.Variable(name) is null)
                 is { } undeclared)
            reason = $"the story does not declare the variable '{undeclared}'; declare it, such as with VAR {undeclared} = 0 (see variables.ink).";
        else
        {
            foreach (var (name, value) in request.Values)
            {
                try
                {
                    _runtime.SetVariable(name, value);
                }
                catch (StoryVariableException exception)
                {
                    // Declared, so only a value ink cannot hold gets here; the ones set before it stay set.
                    reason = exception.Message;
                    break;
                }
            }
        }

        if (reason is not null)
        {
            GD.PushWarning($"{nameof(StoryNode)} '{StoryId}' did not set its variables: {reason}");
            Publish(new StoryVariablesWriteRejectedEvent(request.RequestId, StoryId, reason));
            return;
        }

        Publish(new StoryVariablesWrittenEvent(request.RequestId, StoryId));
    }

    private bool IsAwaiting(string storyId, int turn) =>
        _phase == Phase.AwaitingInput && storyId == StoryId && turn == _turn;

    private void OnWorldState(WorldStateChangedEvent state)
    {
        // Several answers can cross; only a newer world replaces the one held.
        if (state.Revision >= _revision)
        {
            _world = state.World;
            _revision = state.Revision;
        }

        if (_phase == Phase.WaitingForWorld)
            LoadIfReady();
        else if (_phase == Phase.Committing && state.RequestId == _commitRequest && _committing is { } read)
        {
            _committing = null;
            _commitRequest = null;
            Present(read);
        }
    }

    private void OnSource(StorySourceAnsweredEvent answer)
    {
        _sourceRequest = null;
        _imported = PlaysImportedStory ? answer.Story : null;
        _suspended = answer.Suspended;
        if (_imported is null && string.IsNullOrEmpty(StoryPath))
        {
            Fail($"{nameof(StoryNode)} '{Name}' has no {nameof(StoryPath)}, and no story was imported.");
            return;
        }

        LoadIfReady();
    }

    /// <summary>Loads once the world is in and the story service, if asked, has answered.</summary>
    private void LoadIfReady()
    {
        if (_world is not null && _sourceRequest is null)
            Load();
    }

    private void Load()
    {
        var json = _imported?.Json ?? FileAccess.GetFileAsString(StoryPath);
        if (string.IsNullOrEmpty(json))
        {
            Fail($"Could not read '{StoryPath}': {FileAccess.GetOpenError()}.");
            return;
        }

        try
        {
            _runtime = new StoryRuntime(StoryId, json);
        }
        catch (StoryLoadException exception)
        {
            Fail(exception.Message);
            return;
        }

        if (_suspended is { } suspended)
        {
            _suspended = null;
            if (suspended.Id != StoryId)
                GD.PushWarning(
                    $"{nameof(StoryNode)} '{Name}' plays '{StoryId}', not the suspended story '{suspended.Id}'; " +
                    "that one is dropped.");
            else if (!Resume(suspended))
                return;
        }

        // Decided before publishing, so the start never depends on whether the integrations answered already.
        var needsBindings = !_runtime.Externals.IsEmpty;
        _phase = Phase.Binding;
        Publish(new StoryLoadedEvent(StoryId, _runtime));
        if (!needsBindings)
            StartIfBound();
    }

    private void StartIfBound()
    {
        if (_phase != Phase.Binding || !_runtime!.MissingBindings.IsEmpty)
            return;

        if (_runtime.CanContinue)
            ReadNext();
        else
            Present(null);
    }

    private void Choose(int index)
    {
        try
        {
            _runtime!.Choose(index);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            GD.PushWarning($"{nameof(StoryNode)} '{StoryId}' ignored choice {index} of turn {_turn}: {exception.Message}");
            return;
        }

        ReadNext();
    }

    /// <summary>
    /// Goes on from where the story was suspended, with the variables it was handed while suspended set; fails the
    /// story if its state does not load. A variable the story does not declare is skipped with a warning.
    /// </summary>
    private bool Resume(SuspendedStory suspended)
    {
        try
        {
            _runtime!.RestoreState(suspended.State);
        }
        catch (StoryLoadException exception)
        {
            Fail($"Could not go on from where '{StoryId}' was suspended: {exception.Message}");
            return false;
        }

        foreach (var (name, value) in suspended.Variables)
        {
            try
            {
                _runtime.SetVariable(name, value);
            }
            catch (StoryVariableException exception)
            {
                GD.PushWarning(
                    $"{nameof(StoryNode)} '{StoryId}' goes on without the variable '{name}' = {value}: " +
                    $"{exception.InnerException?.Message ?? exception.Message} Declare it in the story, such as with " +
                    $"VAR {name} = {value.ToString()?.ToLowerInvariant()} (see variables.ink).");
            }
        }

        _turn = suspended.Turn;
        return true;
    }

    /// <summary>
    /// Makes the choice the request asks for and hands the story over, if the choices of its turn are on show;
    /// rejects it otherwise. Either way it answers exactly once.
    /// </summary>
    private void Suspend(StorySuspendRequestedEvent request)
    {
        string? reason = null;
        if (!IsAwaiting(request.StoryId, request.Turn))
            reason = $"the story is not waiting for turn {request.Turn} (it is at turn {_turn}, {_phase}).";
        else if (_runtime!.CanContinue)
            reason = $"turn {request.Turn} is a line, not a choice.";
        else
        {
            try
            {
                _runtime.Choose(request.ChoiceIndex);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                reason = exception.Message;
            }
        }

        if (reason is not null)
        {
            GD.PushWarning($"{nameof(StoryNode)} '{StoryId}' did not suspend: {reason}");
            Publish(new StorySuspendRejectedEvent(request.RequestId, StoryId, reason));
            return;
        }

        // Decided before publishing: the scene may be asked to go as soon as the service has the story.
        _phase = Phase.Suspended;
        _directions = [];
        Publish(new StorySuspendedEvent(
            request.RequestId,
            new SuspendedStory(StoryId, _turn, _runtime!.SaveState())
            {
                Awaiting = request.Awaiting ?? ImmutableHashSet<string>.Empty,
            }));
    }

    /// <summary>
    /// Answers with the story's state while it offers the choices of the request's turn, such as for a save game,
    /// without choosing; rejects it otherwise. Either way it answers exactly once, and the story goes on as it was.
    /// </summary>
    private void Snapshot(StorySnapshotRequestedEvent request)
    {
        string? reason = null;
        if (!IsAwaiting(request.StoryId, request.Turn))
            reason = $"the story is not waiting for turn {request.Turn} (it is at turn {_turn}, {_phase}).";
        else if (_runtime!.CanContinue || _runtime.HasEnded)
            reason = $"turn {request.Turn} offers no choices.";

        if (reason is not null)
        {
            Publish(new StorySnapshotRejectedEvent(request.RequestId, StoryId, reason));
            return;
        }

        Publish(new StorySnapshotTakenEvent(
            request.RequestId,
            new SuspendedStory(StoryId, _turn, _runtime!.SaveState()),
            _world!,
            _revision));
    }

    /// <summary>Reads lines until one has something to show, committing any read that changed the world.</summary>
    private void ReadNext()
    {
        while (true)
        {
            _turn++;
            StoryRead read;
            try
            {
                read = _runtime!.Read(_world!, _revision);
            }
            catch (StoryReadException exception)
            {
                Fail(exception.Message);
                return;
            }

            _directions = _directions.AddRange(read.Directions);
            if (read.Transaction.HasChanges)
            {
                Commit(read);
                return;
            }

            if (read.Text.Length > 0 || !_runtime.CanContinue)
            {
                Present(read);
                return;
            }
        }
    }

    private void Commit(StoryRead read)
    {
        // Waiting before asking: the world may answer before Publish returns.
        _phase = Phase.Committing;
        _committing = read;
        _commitRequest = $"{StoryId}#{_turn}";
        Publish(new WorldChangeRequestedEvent(
            _commitRequest,
            read.Transaction.BaseRevision,
            read.Transaction.Changes,
            read.Transaction.TimeAdvance,
            read.Transaction.Calls));
    }

    /// <summary>Publishes what the read left to show; a read of only logic goes straight on to the next.</summary>
    private void Present(StoryRead? read)
    {
        var runtime = _runtime!;
        if (read is { Text.Length: 0 } && runtime.CanContinue)
        {
            ReadNext();
            return;
        }

        // Everything is decided before publishing: a listener may answer at once and move the story on.
        var turn = _turn;
        var canContinue = runtime.CanContinue;
        var hasEnded = runtime.HasEnded;
        var choices = runtime.Choices;
        _phase = hasEnded ? Phase.Ended : Phase.AwaitingInput;
        var directions = _directions;
        _directions = [];

        if (!directions.IsEmpty)
            Publish(new StoryDirectionsEvent(StoryId, turn, directions));
        if (read is { Text.Length: > 0 })
            Publish(new StoryLineEvent(StoryId, turn, read.Text, read.Tags, canContinue));

        if (canContinue)
            return;
        if (hasEnded)
            Publish(new StoryEndedEvent(StoryId, turn));
        else
            Publish(new StoryChoicesEvent(StoryId, turn, choices));
    }

    private void Fail(string reason)
    {
        _phase = Phase.Failed;
        _committing = null;
        _commitRequest = null;
        _directions = [];
        GD.PushError($"{nameof(StoryNode)}: {reason}");
        Publish(new StoryFailedEvent(StoryId, _turn, reason));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
