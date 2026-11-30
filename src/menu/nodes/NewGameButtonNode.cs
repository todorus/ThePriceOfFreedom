#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.SaveGames.Events;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The start menu's new game button. Pressed while there is a save game, it raises <see cref="ConfirmationRequested"/>
/// (connect a confirmation dialog's <c>popup_centered</c>) and starts only on <see cref="Confirm"/> (connect the
/// dialog's <c>confirmed</c>); without a save game it starts at once. Starting asks the save game's owner for a new
/// game, which deletes the save, and switches to <see cref="Scene"/> once it answers.
/// </summary>
/// <remarks>
/// It waits for one answer at a time, by its request id; a press while it waits is ignored, and so is an answer that
/// arrives after the menu left the tree. A failure raises <see cref="ToastShown"/> with the reason.
/// </remarks>
public partial class NewGameButtonNode : Button, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>A new game would replace the save game: ask the player first. Connect to a dialog's <c>popup_centered</c>.</summary>
    [Signal] public delegate void ConfirmationRequestedEventHandler();

    /// <summary>The new game could not start; <paramref name="message"/> says why. Connect to a toast.</summary>
    [Signal] public delegate void ToastShownEventHandler(string message);

    /// <summary>The scene that plays the story: the city map.</summary>
    [Export] public PackedScene? Scene { get; set; }

    private bool _hasSave;
    private string? _pending;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() => Publish(new SaveGameStatusRequestedEvent());

    public override void _Pressed()
    {
        if (_pending is not null)
            return;

        if (_hasSave)
            EmitSignalConfirmationRequested();
        else
            Confirm();
    }

    /// <summary>Starts the new game, replacing the save game. Ignored while one is starting.</summary>
    public void Confirm()
    {
        if (_pending is not null)
            return;

        if (Scene is null)
        {
            GD.PushError($"{nameof(NewGameButtonNode)} '{Name}' has no {nameof(Scene)} to start the game in.");
            EmitSignalToastShown("There is no scene to start the game in.");
            return;
        }

        // Waiting before asking: the owner may answer before Publish returns.
        _pending = Guid.NewGuid().ToString();
        Publish(new SaveGameNewRequestedEvent(_pending));
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SaveGameStatusEvent status:
                _hasSave = status.Exists;
                break;
            case SaveGameNewStartedEvent started when started.RequestId == _pending:
                // Still pending, so nothing more can be pressed while the scene comes in.
                Publish(new SceneChangeRequestedEvent(Scene!.ResourcePath));
                break;
            case SaveGameFailedEvent failed when failed.RequestId == _pending:
                _pending = null;
                EmitSignalToastShown(failed.Reason);
                break;
        }
    }

    public override void _ExitTree() => _pending = null;

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
