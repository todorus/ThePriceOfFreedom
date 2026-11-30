#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Chapters.Events;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Events;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// A screen the story shows instead of the dialog, such as a chapter's opening: the root of its scene. It takes the
/// <see cref="StoryScreenShownEvent"/>s of its kind of screen, plays its animation, and answers with one
/// <see cref="StoryScreenFinishedEvent"/> once the animation has finished and the story has answered every request it
/// made (<see cref="ScreenProgress"/>). It starts hidden, shows itself with the screen and hides once done.
/// </summary>
/// <remarks>
/// Its scene connects <see cref="OpenedEventHandler"/> to its <c>AnimationPlayer</c>'s <c>play</c>, with the
/// animation's name as an extra argument, and the player's <c>animation_finished</c> to
/// <see cref="OnAnimationFinished"/>. A bus participant, so the bus wires it to the story.
/// </remarks>
public abstract partial class StoryScreenNode : Control, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The characters whose power the screen deals with, in the order shown.</summary>
    [ExportCategory("Characters")]
    [Export] public Godot.Collections.Array<CharacterResource> Characters { get; set; } = new();

    /// <summary>The screen opens: play its animation. Connect it to the scene's <c>AnimationPlayer.play</c>.</summary>
    [Signal] public delegate void OpenedEventHandler();

    private ScreenProgress? _progress;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>The screen on show, if any.</summary>
    protected ScreenProgress? Progress => _progress;

    public override void _Ready() => Visible = false;

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case StoryScreenShownEvent shown when Shows(shown.Screen):
                if (_progress is { } previous)
                    GD.PushWarning($"{Name}: turn {shown.Turn} of '{shown.StoryId}' replaces the screen of turn {previous.Turn}, which never finished.");
                _progress = new ScreenProgress(shown.StoryId, shown.Turn);
                Begin(shown);
                break;
            case StoryVariablesReadEvent read when _progress is { } progress && progress.Awaits(read.RequestId):
                _progress = progress.Answered(read.RequestId);
                OnRead(read.Values);
                FinishIfDone();
                break;
            case StoryVariablesWrittenEvent written when _progress is { } progress && progress.Awaits(written.RequestId):
                _progress = progress.Answered(written.RequestId);
                FinishIfDone();
                break;
            case StoryVariablesWriteRejectedEvent rejected when _progress is { } progress && progress.Awaits(rejected.RequestId):
                GD.PushWarning($"{Name}: the story did not record its variables: {rejected.Reason}");
                _progress = progress.Answered(rejected.RequestId);
                FinishIfDone();
                break;
        }
    }

    /// <summary>The screen's animation has finished. Connect the scene's <c>AnimationPlayer.animation_finished</c> here.</summary>
    public void OnAnimationFinished(StringName animation)
    {
        if (_progress is not { } progress)
            return;

        _progress = progress.AnimationFinished();
        FinishIfDone();
    }

    /// <summary>Whether this node shows <paramref name="screen"/>.</summary>
    protected abstract bool Shows(IStoryScreen screen);

    /// <summary>The screen is to be shown: show it, or ask the story for what it needs first.</summary>
    protected abstract void Begin(StoryScreenShownEvent shown);

    /// <summary>The story answered the read asked for with <see cref="RequestVariables"/>.</summary>
    protected abstract void OnRead(ImmutableDictionary<string, object?> values);

    /// <summary>Shows the screen and plays its animation.</summary>
    protected void Open()
    {
        Visible = true;
        EmitSignal(SignalName.Opened);
    }

    /// <summary>The ids of <see cref="Characters"/>, in order; an entry without one is left out.</summary>
    protected ImmutableList<CharacterId> CharacterIds() =>
        Characters
            .Where(character => character is not null && !string.IsNullOrEmpty(character.Id))
            .Select(character => new CharacterId(character.Id))
            .ToImmutableList();

    /// <summary>Asks the story for the values of <paramref name="names"/>; the screen waits for the answer.</summary>
    protected void RequestVariables(ImmutableList<string> names)
    {
        var progress = _progress!;
        var id = $"{Name}:read:{progress.Turn}:{Guid.NewGuid():N}";
        // Waiting before asking: the story may answer before Publish returns.
        _progress = progress.Request(id);
        Publish(new StoryVariablesReadRequestedEvent(id, progress.StoryId, names));
    }

    /// <summary>Sets <paramref name="values"/> on the story; the screen waits for the answer.</summary>
    protected void WriteVariables(ImmutableDictionary<string, object> values)
    {
        var progress = _progress!;
        var id = $"{Name}:write:{progress.Turn}:{Guid.NewGuid():N}";
        _progress = progress.Request(id);
        Publish(new StoryVariablesWriteRequestedEvent(id, progress.StoryId, values));
    }

    /// <summary>Logs each warning for the writer.</summary>
    protected void Warn(IEnumerable<string> warnings)
    {
        foreach (var warning in warnings)
            GD.PushWarning($"{Name}: {warning}");
    }

    private void FinishIfDone()
    {
        if (_progress is not { IsFinished: true } progress)
            return;

        // Decided before publishing: the story may read on, and show the next screen, before Publish returns.
        _progress = null;
        Visible = false;
        Publish(new StoryScreenFinishedEvent(progress.StoryId, progress.Turn));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
