#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;

namespace InteractiveFiction.Music.Nodes;

/// <summary>
/// A scene's music: asks the <c>Music</c> autoload to play <see cref="Stream"/> on <see cref="Channel"/> as the scene
/// comes in, such as the start menu's theme on <c>background</c>. The clip playing there fades out, so the themes of
/// scenes that follow each other crossfade, and a scene that asks for the clip already playing lets it play on.
/// Without a stream, it fades the channel out.
/// </summary>
/// <remarks>
/// It cues once its scene is wired to the bus (<see cref="CueOnSetup"/>), and again on <see cref="Cue"/>, which a
/// signal can call. A bus publisher, so it needs no connections.
/// </remarks>
[GlobalClass]
public partial class MusicCueNode : Node, IDomainEventPublisher
{
    /// <summary>The channel to play on. Themes on the same channel exclude each other.</summary>
    [ExportCategory("Music")]
    [Export]
    public string Channel { get; set; } = MusicChannels.Background;

    /// <summary>The clip's id, such as <c>menu</c>. Empty uses the stream's path.</summary>
    [Export]
    public string Id { get; set; } = "";

    /// <summary>The music; import it with <b>Loop</b> on. Empty fades the channel out.</summary>
    [Export]
    public AudioStream? Stream { get; set; }

    /// <summary>Whether the music pauses while the game is paused, as a drive's does.</summary>
    [Export]
    public bool PausesWithGame { get; set; }

    /// <summary>Whether it cues by itself once its scene is wired to the bus.</summary>
    [ExportCategory("Cueing")]
    [Export]
    public bool CueOnSetup { get; set; } = true;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup()
    {
        if (CueOnSetup)
            Cue();
    }

    /// <summary>Plays the music on its channel, or fades the channel out when there is no stream.</summary>
    public void Cue()
    {
        if (Channel.Trim().Length == 0)
        {
            GD.PushWarning($"{nameof(MusicCueNode)} '{Name}' has no channel, so it cues nothing.");
            return;
        }

        IDomainEvent request = Stream is null
            ? new MusicStopRequestedEvent(Channel)
            : new MusicPlayRequestedEvent(Channel, ClipId(), Stream, PausesWithGame);
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = request });
    }

    private string ClipId()
    {
        var id = Id.Trim();
        if (id.Length > 0)
            return id;
        return Stream!.ResourcePath.Length > 0 ? Stream.ResourcePath : $"stream_{Stream.GetInstanceId()}";
    }
}
