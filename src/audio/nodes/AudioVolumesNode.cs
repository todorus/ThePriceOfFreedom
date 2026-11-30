#nullable enable

using System;
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Options.Events;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Audio.Nodes;

/// <summary>
/// Plays the game's sound at the volumes the player chose. It is the <c>AudioVolumes</c> autoload
/// (<c>scenes/audio_volumes.tscn</c>), so it outlives every scene, and the event bus finds it like any other
/// participant. Once the bus is set up it asks the options' owner for the options, and it sets the volume of the
/// music's, the voices' and the engine's audio bus with every <see cref="GameOptionsChangedEvent"/>.
/// </summary>
/// <remarks>
/// A volume of 0 mutes its bus. A bus the layout (<c>content/audio/bus_layout.tres</c>) does not hold is warned about
/// once and otherwise left alone.
/// </remarks>
public partial class AudioVolumesNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The audio bus the music plays on.</summary>
    [Export]
    public StringName MusicBus { get; set; } = "Music";

    /// <summary>The audio bus the characters' voices play on.</summary>
    [Export]
    public StringName VoiceBus { get; set; } = "Voice";

    /// <summary>
    /// The audio bus the engine plays on. The bungee engine sends every vehicle's sound to a bus named
    /// <c>EngineTone</c> when the layout has one.
    /// </summary>
    [Export]
    public StringName EngineBus { get; set; } = "EngineTone";

    private readonly HashSet<StringName> _missing = new();

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new GameOptionsRequestedEvent() });

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is GameOptionsChangedEvent { Options.Audio: { } audio })
            Apply(audio.Clamped());
    }

    private void Apply(AudioOptions audio)
    {
        SetVolume(MusicBus, audio.MusicVolume);
        SetVolume(VoiceBus, audio.VoiceVolume);
        SetVolume(EngineBus, audio.EngineVolume);
    }

    private void SetVolume(StringName bus, float volume)
    {
        var index = AudioServer.GetBusIndex(bus);
        if (index < 0)
        {
            if (_missing.Add(bus))
                GD.PushWarning($"{nameof(AudioVolumesNode)}: there is no audio bus '{bus}'; its volume is not set.");
            return;
        }

        AudioServer.SetBusMute(index, volume <= 0f);
        if (volume > 0f)
            AudioServer.SetBusVolumeLinear(index, volume);
    }
}
