#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.SaveGames.Events;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// A debug tool in the start menu's dev tools: deletes the save game altogether. The dev tools container
/// (<see cref="DevToolsNode"/>) hides it in a release export; the button also stays disabled there, so it cannot clear
/// the save even if it is moved out of the container. Like <see cref="ContinueButtonNode"/> it
/// sets its own <c>Disabled</c>, while there is no save game or <see cref="SetBusy"/> says the menu is busy.
/// </summary>
public partial class ClearSaveButtonNode : Button, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The save game was cleared, or could not be; <paramref name="message"/> says which. Connect to a toast.</summary>
    [Signal] public delegate void ToastShownEventHandler(string message);

    private bool _hasSave;
    private bool _busy;
    private string? _pending;

    public event Action<DomainEventDto>? EmitDomainEvent;

    private static bool Available => OS.IsDebugBuild();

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
        if (!Available || _pending is not null || !_hasSave || _busy)
            return;

        _pending = Guid.NewGuid().ToString();
        Publish(new SaveGameClearRequestedEvent(_pending));
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SaveGameStatusEvent status:
                _hasSave = status.Exists;
                Refresh();
                break;
            case SaveGameClearedEvent cleared when cleared.RequestId == _pending:
                _pending = null;
                EmitSignalToastShown("The saved game is cleared.");
                break;
            case SaveGameFailedEvent failed when failed.RequestId == _pending:
                _pending = null;
                EmitSignalToastShown(failed.Reason);
                break;
        }
    }

    public override void _ExitTree() => _pending = null;

    private void Refresh() => Disabled = !Available || _busy || !_hasSave;

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
