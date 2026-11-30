#nullable enable

using System;
using System.IO;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Nodes;

/// <summary>
/// Answers story queries and runs story operations that outlive a scene. It is an autoload (<c>StoryService</c> in
/// the project settings), so it sits beside the main scene and the event bus finds it there.
/// </summary>
/// <remarks>
/// <para>
/// On a <see cref="StoryImportRequestedEvent"/> it reads and checks the file off the main thread, so the UI keeps
/// running, and answers with one <see cref="StoryImportedEvent"/> or <see cref="StoryImportFailedEvent"/>. A
/// successful import replaces the story it held. Only the latest request can do that: an earlier one that
/// finishes later fails as superseded.
/// </para>
/// <para>
/// On a <see cref="StorySourceRequestedEvent"/> it answers with the story it holds, or with none, as a
/// <see cref="StorySourceAnsweredEvent"/>.
/// </para>
/// <para>
/// On a <see cref="StorySuspendedEvent"/> it holds the suspended story, in place of any it held, and answers with a
/// <see cref="StorySuspensionStoredEvent"/>. It hands that story out once, with the next source answer, so a story
/// goes on from where it was suspended only in the next scene that plays a story.
/// </para>
/// <para>
/// On a <see cref="StorySuspensionDropRequestedEvent"/>, such as for a new game, it drops the suspended story it holds
/// and answers with a <see cref="StorySuspensionDroppedEvent"/>.
/// </para>
/// <para>
/// A suspended story may await variables (<see cref="SuspendedStory.Awaiting"/>), such as the outcome of a mission.
/// A <see cref="StoryVariablesSetRequestedEvent"/> sets them on it, answered with one
/// <see cref="StoryVariablesSetEvent"/> or <see cref="StoryVariablesSetRejectedEvent"/>, and until the last is set
/// every source request waits: it is answered as soon as the story awaits nothing more. The rules are
/// <see cref="SuspensionHold"/>'s.
/// </para>
/// </remarks>
public partial class StoryServiceNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private ImportedStory? _imported;
    private SuspensionHold _hold = SuspensionHold.Empty;
    private string? _latestImport;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case StoryImportRequestedEvent import:
                _ = ImportAsync(import);
                break;
            case StorySourceRequestedEvent source:
            {
                (_hold, var answers) = _hold.Request(source.RequestId);
                if (answers.IsEmpty && _hold.Held is { } held)
                    GD.Print(
                        $"{nameof(StoryServiceNode)}: the suspended story '{held.Id}' goes on once it has " +
                        $"{string.Join(", ", held.Awaiting)}; request {source.RequestId} waits for it.");
                Answer(answers);
                break;
            }
            case StorySuspendedEvent suspension:
            {
                (_hold, var replaced, var answers) = _hold.Hold(suspension.Story);
                if (replaced is not null)
                    GD.PushWarning($"{nameof(StoryServiceNode)}: the suspended story '{replaced.Id}' was never resumed; it is dropped.");
                Publish(new StorySuspensionStoredEvent(suspension.RequestId, suspension.Story.Id));
                Answer(answers);
                break;
            }
            case StorySuspensionDropRequestedEvent drop:
            {
                (_hold, var dropped, var answers) = _hold.Drop();
                if (dropped is not null)
                    GD.Print($"{nameof(StoryServiceNode)}: the suspended story '{dropped.Id}' is dropped.");
                Publish(new StorySuspensionDroppedEvent(drop.RequestId, dropped?.Id));
                Answer(answers);
                break;
            }
            case StoryVariablesSetRequestedEvent set:
            {
                (_hold, var result, var answers) = _hold.Set(set.Values);
                switch (result)
                {
                    case SuspensionVariablesResult.Accepted accepted:
                        Publish(new StoryVariablesSetEvent(set.RequestId, accepted.StoryId));
                        break;
                    case SuspensionVariablesResult.Rejected rejected:
                        Publish(new StoryVariablesSetRejectedEvent(set.RequestId, rejected.Reason));
                        break;
                }
                Answer(answers);
                break;
            }
        }
    }

    /// <summary>Answers source requests, each with the story imported and the suspended story it was given, if any.</summary>
    private void Answer(System.Collections.Immutable.ImmutableList<SuspensionAnswer> answers)
    {
        foreach (var answer in answers)
            Publish(new StorySourceAnsweredEvent(answer.RequestId, _imported, answer.Suspended));
    }

    private async Task ImportAsync(StoryImportRequestedEvent request)
    {
        _latestImport = request.RequestId;
        if (string.IsNullOrWhiteSpace(request.Path))
        {
            Answer(request, new StoryImportFailed("No file was chosen."));
            return;
        }

        // Godot's paths are resolved here, on the main thread; the thread pool only sees an operating system path.
        var path = request.Path.StartsWith("res://", StringComparison.Ordinal) ||
                   request.Path.StartsWith("user://", StringComparison.Ordinal)
            ? ProjectSettings.GlobalizePath(request.Path)
            : request.Path;

        StoryImportResult result;
        try
        {
            result = await Task.Run(() => Load(path));
        }
        catch (Exception exception)
        {
            result = new StoryImportFailed($"Importing '{request.Path}' failed: {exception.Message}");
        }

        // Godot's synchronization context resumes here on the main thread, a frame or more later.
        if (!IsInstanceValid(this))
            return;

        Answer(request, result);
    }

    /// <summary>Runs on the thread pool: reads the file and checks it is a story the game can play.</summary>
    private static StoryImportResult Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new StoryImportFailed($"Could not read '{path}': {exception.Message}");
        }

        return StoryImporter.Import(StoryImporter.IdFor(path), json);
    }

    private void Answer(StoryImportRequestedEvent request, StoryImportResult result)
    {
        if (request.RequestId != _latestImport)
            result = new StoryImportFailed($"Importing '{request.Path}' was superseded by a newer import.");

        switch (result)
        {
            case StoryImportSucceeded succeeded:
                _imported = succeeded.Story;
                Publish(new StoryImportedEvent(request.RequestId, succeeded.Story.Id));
                break;
            case StoryImportFailed failed:
                GD.PushWarning($"{nameof(StoryServiceNode)}: {failed.Reason}");
                Publish(new StoryImportFailedEvent(request.RequestId, request.Path, failed.Reason));
                break;
        }
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
