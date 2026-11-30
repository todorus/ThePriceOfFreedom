#nullable enable

using System;
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;

namespace InteractiveFiction.Music.Nodes;

/// <summary>
/// Plays the game's music on named channels. It is the <c>Music</c> autoload (<c>scenes/music.tscn</c>), so it
/// outlives every scene and music crossfades across a change of scene, and the bus finds it like any other
/// participant. A <see cref="MusicPlayRequestedEvent"/> fades its clip in on its channel and fades out what played
/// there; a <see cref="MusicStopRequestedEvent"/> fades the channel out. Channels play over each other.
/// </summary>
/// <remarks>
/// <see cref="MusicChannels"/> decides what changes: the clip playing, asked for again on its channel, plays on. Each
/// clip plays on a player of its own, made as it fades in and freed once it has faded out, so any number of changes in
/// a row stay smooth. A stream that does not loop starts over when it ends, until it is stopped. Every change is
/// published as a <see cref="MusicChangedEvent"/>, for telemetry. Its scene's root has <b>Process Mode</b>
/// <c>Always</c>, so fades go on while the game is paused; a clip asked for with <c>PausesWithGame</c> pauses with it.
/// </remarks>
public partial class MusicNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The audio bus the music plays on, so the music volume sets how loud it is.</summary>
    [ExportCategory("Playback")]
    [Export]
    public StringName Bus { get; set; } = "Music";

    /// <summary>How long a clip takes to fade in, in seconds; 0 starts it at full volume.</summary>
    [Export(PropertyHint.Range, "0,10,0.1,or_greater")]
    public float FadeInSeconds { get; set; } = 2f;

    /// <summary>How long a clip takes to fade out, in seconds; 0 stops it at once.</summary>
    [Export(PropertyHint.Range, "0,10,0.1,or_greater")]
    public float FadeOutSeconds { get; set; } = 2f;

    /// <summary>A clip that plays, or still fades out.</summary>
    private sealed class Voice(string channel, string clip, AudioStreamPlayer player)
    {
        public string Channel { get; } = channel;
        public string Clip { get; } = clip;
        public AudioStreamPlayer Player { get; } = player;
        public Tween? Fade { get; set; }
        public bool FadingOut { get; set; }
    }

    private MusicChannels _channels = MusicChannels.Silent;
    private readonly Dictionary<string, Voice> _playing = new(StringComparer.OrdinalIgnoreCase);

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>The id of the clip playing on <paramref name="channel"/>; <c>null</c> when none does.</summary>
    public string? PlayingOn(string channel) => _channels.On(channel);

    public override void _Ready()
    {
        if (AudioServer.GetBusIndex(Bus) < 0)
            GD.PushWarning($"{nameof(MusicNode)} '{Name}': there is no audio bus '{Bus}', so the music plays on 'Master'.");
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case MusicPlayRequestedEvent play:
                OnPlay(play);
                break;
            case MusicStopRequestedEvent { Channel: { } channel } when channel.Trim().Length > 0:
                Apply(_channels.Stop(channel), null, false);
                break;
            case MusicStopRequestedEvent:
                GD.PushWarning($"{nameof(MusicNode)} '{Name}': a stop names no channel, so nothing stops.");
                break;
        }
    }

    private void OnPlay(MusicPlayRequestedEvent play)
    {
        if (play.Channel is null || play.Channel.Trim().Length == 0 || play.Clip is null || play.Clip.Trim().Length == 0)
        {
            GD.PushWarning($"{nameof(MusicNode)} '{Name}': a clip asked for without a channel or an id ('{play.Channel}', '{play.Clip}'), so it does not play.");
            return;
        }
        if (play.Stream is null)
        {
            GD.PushWarning($"{nameof(MusicNode)} '{Name}': the clip '{play.Clip}' on '{play.Channel}' has no stream, so the channel stops.");
            Apply(_channels.Stop(play.Channel), null, false);
            return;
        }
        Apply(_channels.Play(play.Channel, play.Clip), play.Stream, play.PausesWithGame);
    }

    private void Apply((MusicChannels Next, MusicChange Change) step, AudioStream? stream, bool pausesWithGame)
    {
        var (next, change) = step;
        var previous = _channels.On(change.Channel);
        _channels = next;
        if (change.IsNone)
            return;

        if (change.FadeOut is not null && _playing.Remove(change.Channel, out var outgoing))
            FadeOut(outgoing);
        if (change.FadeIn is { } clip && stream is not null)
            _playing[change.Channel] = FadeIn(change.Channel, clip, stream, pausesWithGame);

        EmitDomainEvent?.Invoke(new DomainEventDto
        {
            Value = new MusicChangedEvent(change.Channel, _channels.On(change.Channel), previous),
        });
    }

    private Voice FadeIn(string channel, string clip, AudioStream stream, bool pausesWithGame)
    {
        var player = new AudioStreamPlayer
        {
            Name = $"{channel}_{clip}".ValidateNodeName(),
            Stream = stream,
            Bus = Bus,
            VolumeLinear = FadeInSeconds > 0f ? 0f : 1f,
            ProcessMode = pausesWithGame ? ProcessModeEnum.Pausable : ProcessModeEnum.Inherit,
        };
        var voice = new Voice(channel, clip, player);
        // A stream imported without looping starts over, until the clip is stopped.
        player.Finished += () =>
        {
            if (!voice.FadingOut && IsInstanceValid(player))
                player.Play();
        };
        AddChild(player, forceReadableName: true);
        player.Play();

        if (FadeInSeconds > 0f)
        {
            voice.Fade = CreateTween();
            voice.Fade.TweenProperty(player, AudioStreamPlayer.PropertyName.VolumeLinear.ToString(), 1f, FadeInSeconds);
        }
        return voice;
    }

    private void FadeOut(Voice voice)
    {
        voice.FadingOut = true;
        voice.Fade?.Kill();

        if (FadeOutSeconds <= 0f)
        {
            Release(voice);
            return;
        }

        // From wherever a fade-in had got to, so a clip cut short fades out as smoothly as one at full volume.
        voice.Fade = CreateTween();
        voice.Fade.TweenProperty(voice.Player, AudioStreamPlayer.PropertyName.VolumeLinear.ToString(), 0f,
            FadeOutSeconds * Math.Clamp(voice.Player.VolumeLinear, 0f, 1f));
        voice.Fade.TweenCallback(Callable.From(() => Release(voice)));
    }

    private static void Release(Voice voice)
    {
        if (!IsInstanceValid(voice.Player))
            return;
        voice.Player.Stop();
        voice.Player.QueueFree();
    }
}
