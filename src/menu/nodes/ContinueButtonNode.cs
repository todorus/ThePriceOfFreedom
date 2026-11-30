#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.SaveGames.Events;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The start menu's continue button. It can be pressed only while there is a save game, and takes the focus when the
/// menu opens with one. Pressed, it asks the save game's owner to go on from the save game, and switches to
/// <see cref="Scene"/> once it answers.
/// </summary>
/// <remarks>
/// It sets its own <c>Disabled</c>, from the save game's status and <see cref="SetBusy"/>: connect the menu's busy
/// signals (the story import's <c>Busy</c>) to <see cref="SetBusy"/>, never to <c>set_disabled</c>, which would enable it
/// without a save game. It waits for one answer at a time, by its request id. A failure raises
/// <see cref="ToastShown"/> with the reason.
/// </remarks>
public partial class ContinueButtonNode : Button, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The save game could not be continued; <paramref name="message"/> says why. Connect to a toast.</summary>
    [Signal] public delegate void ToastShownEventHandler(string message);

    /// <summary>The scene that plays the story: the city map.</summary>
    [Export] public PackedScene? Scene { get; set; }

    private bool _hasSave;
    private bool _busy;
    private bool _focused;
    private string? _pending;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Ready() => Refresh();

    public void OnBusSetup() => Publish(new SaveGameStatusRequestedEvent());

    /// <summary>Whether something else in the menu is busy, such as a story import; the button is disabled meanwhile.</summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        Refresh();
    }

    public override void _Pressed()
    {
        if (_pending is not null || !_hasSave || _busy)
            return;

        if (Scene is null)
        {
            GD.PushError($"{nameof(ContinueButtonNode)} '{Name}' has no {nameof(Scene)} to continue the game in.");
            EmitSignalToastShown("There is no scene to continue the game in.");
            return;
        }

        // Waiting before asking: the owner may answer before Publish returns.
        _pending = Guid.NewGuid().ToString();
        Publish(new SaveGameContinueRequestedEvent(_pending));
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SaveGameStatusEvent status:
                _hasSave = status.Exists;
                Refresh();
                // The menu opens on Continue when there is something to continue.
                if (_hasSave && !_focused && !Disabled && IsInsideTree())
                {
                    _focused = true;
                    GrabFocus();
                }
                break;
            case SaveGameContinuedEvent continued when continued.RequestId == _pending:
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

    private void Refresh() => Disabled = _busy || !_hasSave;

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
