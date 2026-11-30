#nullable enable

using System;
using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.SaveGames.Events;
using InteractiveFiction.SaveGames.Models;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.SaveGames.Nodes;

/// <summary>
/// The owner of the one save game. It is the <c>SaveGame</c> autoload (<c>scenes/save_game.tscn</c>), so it outlives
/// every scene, and the event bus finds it like any other participant. The save is a file in the player's data folder
/// (<see cref="SavePath"/>), so the player never sees a file dialog.
/// </summary>
/// <remarks>
/// <para>
/// <b>Saving.</b> Whenever a story offers its choices on the map (<see cref="MapOptionsOfferedEvent"/>) it asks that
/// story for its state (<see cref="StorySnapshotRequestedEvent"/>) and writes it, with what every feature keeps of the
/// world (<see cref="WorldSave"/>). Nothing is saved while driving: the story is suspended then, and the map offers
/// nothing. Stories a writer imported (<see cref="StoryImporter.IdFor"/>) are never saved.
/// </para>
/// <para>
/// <b>Continue</b> and <b>new game</b> are operations of a few steps (<see cref="SaveGameOperation"/>), each a request to
/// the world's owner or the story service, answered with exactly one success or <see cref="SaveGameFailedEvent"/>. One
/// runs at a time.
/// </para>
/// </remarks>
public partial class SaveGameNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>Where the save game is kept.</summary>
    [Export]
    public string SavePath { get; set; } = "user://save.json";

    // The latest snapshot asked for; an answer to any earlier one is ignored.
    private string? _snapshotRequest;
    private SaveGameOperation? _operation;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Whether there is a save game to continue.</summary>
    public bool Exists => FileAccess.FileExists(SavePath);

    public void OnBusSetup() => PublishStatus();

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SaveGameStatusRequestedEvent:
                PublishStatus();
                break;
            case MapOptionsOfferedEvent offered:
                RequestSnapshot(offered);
                break;
            case StorySnapshotTakenEvent taken when taken.RequestId == _snapshotRequest:
                _snapshotRequest = null;
                Write(taken);
                break;
            case StorySnapshotRejectedEvent rejected when rejected.RequestId == _snapshotRequest:
                _snapshotRequest = null;
                GD.Print($"{nameof(SaveGameNode)}: not saved, '{rejected.StoryId}' {rejected.Reason}");
                break;
            case SaveGameContinueRequestedEvent request:
                Continue(request.RequestId);
                break;
            case SaveGameNewRequestedEvent request:
                NewGame(request.RequestId);
                break;
            case SaveGameClearRequestedEvent request:
                Clear(request.RequestId);
                break;
            case WorldStateChangedEvent state when _operation is { } operation && operation.Awaits(state.RequestId):
                OnWorld(operation, state);
                break;
            case WorldChangeRejectedEvent rejected when _operation is { } operation && operation.Awaits(rejected.RequestId):
                Fail(operation, $"The world could not be set up: {rejected.Reason}");
                break;
            case StorySuspensionStoredEvent stored when _operation is { } operation && operation.Awaits(stored.RequestId):
                Finish(operation.Next());
                break;
            case StorySuspensionDroppedEvent dropped when _operation is { } operation && operation.Awaits(dropped.RequestId):
                Finish(operation.Next());
                break;
        }
    }

    private void RequestSnapshot(MapOptionsOfferedEvent offered)
    {
        if (offered.StoryId.StartsWith(StoryImporter.IdPrefix, StringComparison.Ordinal) || _operation is not null)
            return;

        // Waiting before asking: the story may answer before Publish returns.
        _snapshotRequest = Guid.NewGuid().ToString();
        Publish(new StorySnapshotRequestedEvent(_snapshotRequest, offered.StoryId, offered.Turn));
    }

    private void Write(StorySnapshotTakenEvent taken)
    {
        var story = taken.Story;
        string text;
        try
        {
            text = SaveGameFormat.Write(new SaveGame(story, WorldSave.Save(taken.World)));
        }
        catch (Exception exception) when (exception is UnsupportedWorldTypeException or InvalidOperationException)
        {
            SaveFailed(story, $"the world could not be saved: {exception.Message}");
            return;
        }

        // Written beside the save and moved over it, so a game closed while writing never leaves half a save.
        var temporary = SavePath + ".tmp";
        using (var file = FileAccess.Open(temporary, FileAccess.ModeFlags.Write))
        {
            if (file is null)
            {
                SaveFailed(story, $"'{temporary}' could not be written ({FileAccess.GetOpenError()}).");
                return;
            }

            file.StoreString(text);
        }

        var error = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temporary), ProjectSettings.GlobalizePath(SavePath));
        if (error != Error.Ok)
        {
            SaveFailed(story, $"'{temporary}' could not be moved to '{SavePath}' ({error}).");
            return;
        }

        GD.Print($"{nameof(SaveGameNode)}: saved '{story.Id}' at turn {story.Turn} to '{SavePath}'.");
        Publish(new SaveGameSavedEvent(story.Id, story.Turn, SavePath));
        PublishStatus();
    }

    private void SaveFailed(SuspendedStory story, string reason)
    {
        GD.PushError($"{nameof(SaveGameNode)}: '{story.Id}' at turn {story.Turn} was not saved: {reason}");
        Publish(new SaveGameSaveFailedEvent(story.Id, story.Turn, reason));
    }

    private void Continue(string requestId)
    {
        if (Busy(requestId))
            return;

        if (!Exists)
        {
            Reject(requestId, "There is no saved game to continue.");
            return;
        }

        var text = FileAccess.GetFileAsString(SavePath);
        if (string.IsNullOrEmpty(text) && FileAccess.GetOpenError() != Error.Ok)
        {
            Reject(requestId, $"The saved game could not be read ({FileAccess.GetOpenError()}).");
            return;
        }

        switch (SaveGameFormat.Read(text))
        {
            case SaveGameRead.Loaded loaded:
                Start(SaveGameOperation.Continue(requestId, loaded.Save));
                break;
            case SaveGameRead.Unreadable unreadable:
                Reject(requestId, $"The saved game cannot be continued. {unreadable.Reason}");
                break;
        }
    }

    private void NewGame(string requestId)
    {
        if (Busy(requestId) || !Delete(requestId))
            return;

        Start(SaveGameOperation.NewGame(requestId));
    }

    private void Clear(string requestId)
    {
        if (Busy(requestId) || !Delete(requestId))
            return;

        GD.Print($"{nameof(SaveGameNode)}: the saved game is cleared.");
        Publish(new SaveGameClearedEvent(requestId));
    }

    /// <summary>Deletes the save game, if there is one; rejects the request and answers false if it cannot.</summary>
    private bool Delete(string requestId)
    {
        if (!Exists)
            return true;

        var error = DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
        if (error != Error.Ok)
        {
            Reject(requestId, $"The saved game could not be deleted ({error}).");
            return false;
        }

        PublishStatus();
        return true;
    }

    private bool Busy(string requestId)
    {
        if (_operation is null)
            return false;

        Reject(requestId, $"The game is still setting up ({_operation.Kind}).");
        return true;
    }

    private void Start(SaveGameOperation operation)
    {
        // Waiting before asking: the world may answer before Publish returns.
        _operation = operation;
        Publish(new WorldResetRequestedEvent(operation.AwaitedRequest!));
    }

    private void OnWorld(SaveGameOperation operation, WorldStateChangedEvent state)
    {
        var next = operation.Next();
        _operation = next;
        switch (next.Step)
        {
            case SaveGameStep.LoadingWorld:
            {
                var loaded = WorldSave.Load(new WorldTransaction(state.World, state.Revision), next.Save!.World);
                foreach (var warning in loaded.Warnings)
                    GD.PushWarning($"{nameof(SaveGameNode)}: {warning}");
                var transaction = loaded.Transaction;
                Publish(new WorldChangeRequestedEvent(
                    next.AwaitedRequest!,
                    transaction.BaseRevision,
                    transaction.Changes,
                    transaction.TimeAdvance,
                    ImmutableList.Create("continue the saved game")));
                break;
            }
            case SaveGameStep.StoringStory:
                Publish(new StorySuspendedEvent(next.AwaitedRequest!, next.Save!.Story));
                break;
            case SaveGameStep.DroppingStory:
                Publish(new StorySuspensionDropRequestedEvent(next.AwaitedRequest!));
                break;
        }
    }

    private void Finish(SaveGameOperation operation)
    {
        _operation = null;
        switch (operation.Kind)
        {
            case SaveGameOperationKind.Continue:
                GD.Print($"{nameof(SaveGameNode)}: continues '{operation.Save!.Story.Id}' from turn {operation.Save.Story.Turn}.");
                Publish(new SaveGameContinuedEvent(operation.RequestId, operation.Save.Story.Id));
                break;
            case SaveGameOperationKind.NewGame:
                GD.Print($"{nameof(SaveGameNode)}: a new game starts.");
                Publish(new SaveGameNewStartedEvent(operation.RequestId));
                break;
        }
    }

    private void Fail(SaveGameOperation operation, string reason)
    {
        _operation = null;
        Reject(operation.RequestId, reason);
    }

    private void Reject(string requestId, string reason)
    {
        GD.PushWarning($"{nameof(SaveGameNode)}: {reason}");
        Publish(new SaveGameFailedEvent(requestId, reason));
    }

    private void PublishStatus() => Publish(new SaveGameStatusEvent(Exists));

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
