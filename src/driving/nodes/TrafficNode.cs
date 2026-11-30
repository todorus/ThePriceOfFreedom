#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using NVector2 = System.Numerics.Vector2;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Simulates movement, lane changes and traps; publishes complete world-space frames.</summary>
[GlobalClass]
public partial class TrafficNode : Node3D
{
    private Drive? _drive;
    private TrafficRoad? _road;
    private TrafficState _state = TrafficState.Empty;
    private RoutePoint _bike;
    private long _generation;
    private int _revision;
    private long _sequence;

    [Signal]
    public delegate void TrafficFrameEventHandler(TrafficFrameDto frame);

    /// <summary>
    /// The road to drive on. A new generation starts the traffic over; the same generation at a newer revision is the
    /// road built on past a fork, and the cars drive on along it. Older configurations are ignored.
    /// </summary>
    public void OnConfigured(TrafficConfigurationDto dto)
    {
        if (dto.Generation == _generation && dto.Revision > _revision)
        {
            _revision = dto.Revision;
            _drive = dto.Drive;
            _road = dto.Road;
            return;
        }

        if (dto.Generation <= _generation)
            return;
        _generation = dto.Generation;
        _revision = dto.Revision;
        _sequence = 0;
        _drive = dto.Drive;
        _road = dto.Road;
        _state = TrafficState.Empty;
        if (_drive is not { } drive || _road is not { } road)
            return;
        _bike = drive.Start;
        _state = TrafficFlow.Start(road, _bike);
        PublishFrame();
    }

    /// <summary>Where the bike is. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        if (_drive is not { } drive)
            return;
        _bike = drive.Network.Locate(new NVector2(position.X, position.Z), _bike);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_road is null)
            return;
        _state = TrafficFlow.Step(_state, _road, _bike, delta);
        PublishFrame();
    }

    private void PublishFrame()
    {
        if (_drive is not { } drive || _road is not { } road)
            return;
        var cars = _state.Cars
            .Select(car => (car.Id, Transform: Placement(drive, road, car)))
            .Where(placed => placed.Transform is not null)
            .Select(placed => new CarPlacement(placed.Id, placed.Transform!.Value))
            .ToImmutableList();
        EmitSignal(SignalName.TrafficFrame, new TrafficFrameDto
        {
            Generation = _generation,
            Sequence = ++_sequence,
            Cars = cars,
        });
    }

    private static Transform3D? Placement(Drive drive, TrafficRoad road, TrafficCar car)
    {
        if (road.Place(car, road.Settings.LaneChangeTime) is not var (point, lateral)
            || !drive.Network.Sections.TryGetValue(point.Section, out var section))
            return null;
        var frame = section.Frame;
        var position = frame.PointAt(point.T, point.Offset);
        var along = frame.Forward(point.T);
        // Changing lane, the car turns towards the lane it moves into, as far as it moves across for how fast it goes.
        var forward = along * car.Speed + frame.Normal(point.T) * lateral;
        forward = forward.LengthSquared() > 1e-6f ? System.Numerics.Vector2.Normalize(forward) : along;
        return new Transform3D(
            Basis.LookingAt(new Vector3(forward.X, 0, forward.Y), Vector3.Up),
            new Vector3(position.X, 0, position.Y));
    }
}
