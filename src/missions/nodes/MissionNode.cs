#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Missions.Events;
using InteractiveFiction.Missions.Models;
using InteractiveFiction.Story.Events;

namespace InteractiveFiction.Missions.Nodes;

/// <summary>
/// Runs the mission the player picked on the map (<see cref="MissionChosenEvent"/>): it suspends the story with the
/// mission's choice made, then drives the journey in <see cref="DrivingScene"/>, and the drive returns to the scene
/// the mission set off from, where the story goes on.
/// </summary>
/// <remarks>
/// It asks the story to suspend (<see cref="StorySuspendRequestedEvent"/>), awaiting the mission's outcome
/// (<see cref="MissionOutcome.Awaited"/>, which <see cref="MissionOutcomeNode"/> sets once the drive is over), and changes scene only once the story
/// service holds the story (<see cref="StorySuspensionStoredEvent"/> with the same request id), so the story is never
/// freed with the scene before it is safe. A rejected suspension drops the mission with an error. It runs one mission
/// at a time and ignores any other picked while one waits. Where to return to is the scene it is in, which it learns
/// from <see cref="SceneChangedEvent"/>. The drive is, for now, always the start menu's test drive, with the mission's
/// time limit, if it has one, its direction, and its destination, where <see cref="MissionOutcomeNode"/> moves the
/// player once the drive is over.
/// </remarks>
[GlobalClass]
public partial class MissionNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The scene the journey is driven in.</summary>
    [Export(PropertyHint.File, "*.tscn")]
    public string DrivingScene { get; set; } = "res://scenes/driving/driving.tscn";

    /// <summary>How far the drive goes, from the start to the target.</summary>
    [Export(PropertyHint.Range, "100,20000,10,or_greater,suffix:m")]
    public float Distance { get; set; } = 3000f;

    /// <summary>How many times the route splits along the way.</summary>
    [Export(PropertyHint.Range, "0,20,1,or_greater")]
    public int Forks { get; set; } = 2;

    private string? _currentScene;

    // The mission waiting for the story to be suspended, and the request it waits on.
    private MissionChosenEvent? _mission;
    private string? _request;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SceneChangedEvent changed:
                _currentScene = changed.ScenePath;
                break;
            case MissionChosenEvent mission:
                Start(mission);
                break;
            case StorySuspensionStoredEvent stored when stored.RequestId == _request:
                Drive();
                break;
            case StorySuspendRejectedEvent rejected when rejected.RequestId == _request:
                GD.PushError(
                    $"{nameof(MissionNode)} '{Name}' dropped the mission to '{_mission?.Destination}': the story " +
                    $"'{rejected.StoryId}' did not suspend: {rejected.Reason}");
                _mission = null;
                _request = null;
                break;
        }
    }

    private void Start(MissionChosenEvent mission)
    {
        if (_mission is { } running)
        {
            GD.PushWarning(
                $"{nameof(MissionNode)} '{Name}' ignored the mission to '{mission.Destination}': the mission to " +
                $"'{running.Destination}' is under way.");
            return;
        }

        if (string.IsNullOrEmpty(_currentScene))
        {
            GD.PushError(
                $"{nameof(MissionNode)} '{Name}' cannot start the mission to '{mission.Destination}': it does not know " +
                "which scene to return to. Run the main scene.");
            return;
        }

        // Waiting before asking: the story and the service may answer before Publish returns.
        _mission = mission;
        _request = Guid.NewGuid().ToString();
        Publish(new StorySuspendRequestedEvent(
            _request, mission.StoryId, mission.Turn, mission.ChoiceIndex, MissionOutcome.Awaited));
    }

    private void Drive()
    {
        // The mission stays under way: the scene is about to go, and nothing should start another.
        _request = null;
        Publish(new SceneChangeRequestedEvent(
            DrivingScene,
            new DriveRequestedEvent(
                Distance,
                Forks,
                ReturnScene: _currentScene,
                TimeLimit: _mission?.Mission.TimeLimit,
                Destination: _mission?.Mission.Destination,
                Direction: _mission?.Mission.Direction ?? TravelDirection.Right)));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
