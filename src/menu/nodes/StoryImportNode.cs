#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Story.Events;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The start menu's story import. Given a file by <see cref="Import"/> (connect the file dialog's
/// <c>file_selected</c>), it asks the story service to load it and raises <see cref="Busy"/> while it waits. Once
/// the story is loaded it asks to switch to <see cref="CityMap"/>, which plays it. If the story fails to load, it
/// raises <see cref="ToastShown"/> with the reason and is no longer busy.
/// </summary>
/// <remarks>
/// It waits for one import at a time, by its request id; an answer to any other request is ignored, and so is an
/// answer that arrives after the node left the tree. It stays busy after a successful import, so nothing in the
/// menu can be pressed while the city map comes in.
/// </remarks>
public partial class StoryImportNode : VBoxContainer, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>Whether an import is loading. Connect to the menu buttons' <c>set_disabled</c> and the loading overlay's <c>set_visible</c>.</summary>
    [Signal] public delegate void BusyEventHandler(bool busy);

    /// <summary>The story could not be imported; <paramref name="message"/> says why. Connect to a toast.</summary>
    [Signal] public delegate void ToastShownEventHandler(string message);

    /// <summary>The scene that plays the imported story.</summary>
    [Export] public PackedScene? CityMap { get; set; }

    private string? _pending;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Imports the ink JSON at <paramref name="path"/>. Ignored while another import is loading.</summary>
    public void Import(string path)
    {
        if (_pending is not null)
            return;

        if (CityMap is null)
        {
            GD.PushError($"{nameof(StoryImportNode)} '{Name}' has no {nameof(CityMap)} to play the story in.");
            EmitSignalToastShown("There is no scene to play the imported story in.");
            return;
        }

        // Waiting before asking: the service may answer before Publish returns.
        _pending = Guid.NewGuid().ToString();
        EmitSignalBusy(true);
        Publish(new StoryImportRequestedEvent(_pending, path));
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case StoryImportedEvent imported when imported.RequestId == _pending:
                _pending = null;
                Publish(new SceneChangeRequestedEvent(CityMap!.ResourcePath));
                break;
            case StoryImportFailedEvent failed when failed.RequestId == _pending:
                _pending = null;
                EmitSignalBusy(false);
                EmitSignalToastShown(failed.Reason);
                break;
        }
    }

    public override void _ExitTree()
    {
        // A late answer belongs to an import nobody waits for any more.
        _pending = null;
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
