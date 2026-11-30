#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Options.Events;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Options.Nodes;

/// <summary>
/// The options screen: the volume sliders for the music, the voices and the engine. It is <c>scenes/options_screen.tscn</c>,
/// which the start menu and the pause menu instance; it knows neither, and they open it and hear it close through its
/// <see cref="Open"/>, <see cref="Close"/> and signals.
/// </summary>
/// <remarks>
/// <para>
/// A bus participant, so the bus wires it. Once set up it asks the options' owner for the options, and it raises
/// <see cref="MusicVolumeChangedEventHandler"/>, <see cref="VoiceVolumeChangedEventHandler"/> and
/// <see cref="EngineVolumeChangedEventHandler"/> to show them; connect those to the sliders' <c>set_value_no_signal</c>,
/// so showing a value does not ask for it again.
/// </para>
/// <para>
/// A slider moved (its <c>value_changed</c> connected to <see cref="OnMusicVolumeChanged"/> and the like) asks the owner
/// for the change at once, so the player hears it, with a <see cref="GameOptionsChangeRequestedEvent"/>. The owner
/// answers each request; <see cref="OptionsEditor"/> keeps track of which answer belongs to the latest request, so an
/// older answer never moves a slider back. A rejected latest request shows the owner's options again.
/// </para>
/// <para>
/// <c>ui_cancel</c> (Esc, controller B) closes the screen while it is shown, as its Back button does.
/// </para>
/// </remarks>
public partial class OptionsScreenNode : Control, IDomainEventConsumer, IDomainEventPublisher
{
    private static readonly StringName Cancel = "ui_cancel";

    /// <summary>The music volume to show, from 0 to 1.</summary>
    [Signal] public delegate void MusicVolumeChangedEventHandler(float volume);

    /// <summary>The voice volume to show, from 0 to 1.</summary>
    [Signal] public delegate void VoiceVolumeChangedEventHandler(float volume);

    /// <summary>The engine volume to show, from 0 to 1.</summary>
    [Signal] public delegate void EngineVolumeChangedEventHandler(float volume);

    /// <summary>The screen is shown. Connect it to the first slider's <c>grab_focus</c>.</summary>
    [Signal] public delegate void OpenedEventHandler();

    /// <summary>The screen is hidden. The host gives the focus back to the button that opened it.</summary>
    [Signal] public delegate void ClosedEventHandler();

    private OptionsEditor _editor = OptionsEditor.Empty;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() => Publish(new GameOptionsRequestedEvent());

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case GameOptionsChangedEvent changed:
                Apply(_editor.Answer(changed.Options, changed.RequestId));
                break;
            case GameOptionsChangeRejectedEvent rejected:
                if (rejected.RequestId == _editor.PendingId)
                    GD.PushWarning($"{nameof(OptionsScreenNode)}: the options could not be kept: {rejected.Reason}");
                Apply(_editor.Reject(rejected.RequestId));
                break;
        }
    }

    /// <summary>Shows the screen. Connect the button that opens it here.</summary>
    public void Open()
    {
        if (Visible)
            return;
        Visible = true;
        EmitSignal(SignalName.Opened);
    }

    /// <summary>Hides the screen. Connect its Back button here.</summary>
    public void Close()
    {
        if (!Visible)
            return;
        Visible = false;
        EmitSignal(SignalName.Closed);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || !@event.IsActionPressed(Cancel))
            return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    /// <summary>The music slider moved. Connect its <c>value_changed</c> here.</summary>
    public void OnMusicVolumeChanged(double volume) => Edit(audio => audio with { MusicVolume = (float)volume });

    /// <summary>The voice slider moved. Connect its <c>value_changed</c> here.</summary>
    public void OnVoiceVolumeChanged(double volume) => Edit(audio => audio with { VoiceVolume = (float)volume });

    /// <summary>The engine slider moved. Connect its <c>value_changed</c> here.</summary>
    public void OnEngineVolumeChanged(double volume) => Edit(audio => audio with { EngineVolume = (float)volume });

    private void Edit(Func<AudioOptions, AudioOptions> change)
    {
        if (_editor.Shown is not { } shown)
            return;

        // Waiting before asking: the owner may answer before Publish returns.
        var id = Guid.NewGuid().ToString();
        var (editor, request) = _editor.Edit(id, change(shown.Audio));
        _editor = editor;
        if (request is not null)
            Publish(new GameOptionsChangeRequestedEvent(id, request));
    }

    private void Apply((OptionsEditor Editor, bool Refresh) change)
    {
        _editor = change.Editor;
        if (!change.Refresh || _editor.Shown is not { Audio: var audio })
            return;

        EmitSignal(SignalName.MusicVolumeChanged, audio.MusicVolume);
        EmitSignal(SignalName.VoiceVolumeChanged, audio.VoiceVolume);
        EmitSignal(SignalName.EngineVolumeChanged, audio.EngineVolume);
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
