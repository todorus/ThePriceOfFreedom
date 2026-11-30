#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using Godot.Collections;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Music.Authoring;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;
using InteractiveFiction.Story.Events;
using BlipsAndBlops.Scenes.Events;

namespace InteractiveFiction.Music.Nodes;

/// <summary>
/// Cues the location music: the looping track of the place a scene is set, on the <c>location</c> channel of the
/// <c>Music</c> autoload, over the background music. A story line tagged <c>#bgm_&lt;id&gt;</c> asks for the track
/// registered under that id in <see cref="Tracks"/>, and the one playing fades out, so two tracks crossfade.
/// <c>#bgm_stop</c>, the dialog handing over to the map (<see cref="MapOptionsOfferedEvent"/>), the story's end or
/// failure, and a change of scene fade it out. It is <c>scenes/location_music.tscn</c>, in the city map.
/// </summary>
/// <remarks>
/// It only asks (<see cref="MusicPlayRequestedEvent"/>, <see cref="MusicStopRequestedEvent"/>); the autoload decides
/// and plays, so the track playing, asked for again, plays on. An id with no track asks for a stop.
/// <para>
/// A track with no id, no stream, an id another track already has, or the id <c>stop</c> (the keyword of
/// <c>#bgm_stop</c>) is left out with a warning, and shown as a warning in the editor. An id a story asks for that no
/// track has is warned about once.
/// </para>
/// </remarks>
[Tool]
public partial class LocationMusicNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private Array<LocationTrackResource> _tracks = new();

    /// <summary>The location tracks, each under the bgm id a story's <c>#bgm_&lt;id&gt;</c> tag names it by.</summary>
    [ExportCategory("Tracks")]
    [Export]
    public Array<LocationTrackResource> Tracks
    {
        get => _tracks;
        set
        {
            _tracks = value ?? new();
            _registry = null;
            UpdateConfigurationWarnings();
        }
    }

    private System.Collections.Generic.Dictionary<string, AudioStream>? _registry;
    private readonly HashSet<string> _warned = [];

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
            return;
        foreach (var problem in Problems())
            GD.PushWarning($"{nameof(LocationMusicNode)} '{Name}': {problem}");
    }

    public override string[] _GetConfigurationWarnings() => Problems().ToArray();

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case StoryLineEvent line:
                OnLine(line);
                break;
            case MapOptionsOfferedEvent or StoryEndedEvent or StoryFailedEvent or SceneChangeRequestedEvent:
                Stop();
                break;
        }
    }
    /// <summary>The ids of the tracks that play, and where each plays from; the tracks that cannot are left out.</summary>
    private System.Collections.Generic.Dictionary<string, AudioStream> Registry()
    {
        if (_registry is not null)
            return _registry;
        _registry = new System.Collections.Generic.Dictionary<string, AudioStream>(StringComparer.Ordinal);
        foreach (var track in Tracks)
        {
            if (track is null || track.Stream is null || track.Id.Trim().Length == 0 ||
                LocationMusicTags.IsStop(track.Id))
                continue;
            _registry.TryAdd(track.Id.Trim(), track.Stream);
        }
        return _registry;
    }

    /// <summary>Why a track in <see cref="Tracks"/> is left out, one line each.</summary>
    private IEnumerable<string> Problems()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < Tracks.Count; index++)
        {
            var track = Tracks[index];
            if (track is null)
                continue;
            var id = track.Id.Trim();
            var named = id.Length == 0 ? $"track {index + 1}" : $"track {index + 1} ('{id}')";
            if (id.Length == 0)
                yield return $"{named} has no id, so no story can play it.";
            else if (LocationMusicTags.IsStop(id))
                yield return $"{named} has the id '{id}', which is the keyword of #{LocationMusicTags.Prefix}{LocationMusicTags.StopId}: " +
                             "it stops the music, so the track never plays. Give it another id.";
            else if (!seen.Add(id))
                yield return $"{named} has the same id as a track before it, so it never plays.";
            if (track.Stream is null)
                yield return $"{named} has no stream, so it plays nothing.";
        }
    }

    private void OnLine(StoryLineEvent line)
    {
        var reading = LocationMusicTags.Read(line.Tags);
        foreach (var warning in reading.Warnings)
            GD.PushWarning($"{nameof(LocationMusicNode)} '{Name}', story '{line.StoryId}', turn {line.Turn}: {warning}");

        switch (reading.Cue)
        {
            case PlayTrack play:
                var registry = Registry();
                if (LocationMusicTags.Find(play.Id, registry.Keys) is { } id)
                {
                    Publish(new MusicPlayRequestedEvent(MusicChannels.Location, id, registry[id]));
                    break;
                }
                if (_warned.Add(play.Id))
                    GD.PushWarning($"{nameof(LocationMusicNode)} '{Name}', story '{line.StoryId}', turn {line.Turn}: " +
                                   $"there is no location track '{play.Id}', so none plays.");
                Stop();
                break;
            case StopTrack:
                Stop();
                break;
        }
    }

    private void Stop() => Publish(new MusicStopRequestedEvent(MusicChannels.Location));

    private void Publish(IDomainEvent request) => EmitDomainEvent?.Invoke(new DomainEventDto { Value = request });
}
