#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using InteractiveFiction.Roads.Events;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using Godot.Collections;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Authoring;
using InteractiveFiction.Roads.Models;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;
using NumericsVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// Shows the city map to the player and previews the journey of the option pointed at. It is handed the road network
/// once (<see cref="OnNetworkLoaded"/>), reads where the player character is from the world, hears the conversations
/// and missions the story offers (<see cref="MapOptionsOfferedEvent"/>), is told which of them is pointed at
/// (<see cref="OnOptionHovered"/>), and passes what to draw on through signals: the roads, the locations, and the
/// route of the option pointed at. That is, for a conversation, the route from where the player is to its location,
/// and none if the player is there; for a mission, the route from its start to its destination, wherever the player is
/// (<see cref="MapOption.Route"/>).
/// <para>
/// Once the player picks an option (<see cref="MapOptionChosenEvent"/>), its route, from where the player was when
/// the options were offered, stays on the map as the journey, while the player travels and the story goes on, until
/// the story offers the next options.
/// </para>
/// </summary>
/// <remarks>
/// Positions are relative to the map: keep this node and the nodes that draw for it at the map node's origin. Only
/// locations have markers, so only they offer options.
/// </remarks>
public partial class CityMapNode : Node3D, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>Every road, as pairs of points (start, end, …).</summary>
    [Signal] public delegate void RoadsChangedEventHandler(Vector3[] segments);

    /// <summary>The route of the option pointed at, as pairs of points; empty when there is none.</summary>
    [Signal] public delegate void RouteChangedEventHandler(Vector3[] segments);

    /// <summary>
    /// The route of the last option picked, as pairs of points; empty once the next options are offered.
    /// </summary>
    [Signal] public delegate void JourneyChangedEventHandler(Vector3[] segments);

    /// <summary>Where each location lies, with the location at the same index.</summary>
    [Signal] public delegate void LocationsPlacedEventHandler(Vector3[] positions, Array<LocationResource> locations);

    private RoadNetwork? _network;
    private GameWorld? _world;
    private long _revision = -1;
    private int? _hovered;
    private ImmutableList<MapOption> _options = ImmutableList<MapOption>.Empty;
    private LocationId? _previewDestination;
    private LocationId? _journeyDestination;

    // Where the player was when the options were offered: where a conversation's journey sets off from.
    private LocationId? _origin;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Takes the network to show. Connect the map's <c>RoadNetworkNode.NetworkLoaded</c> here.</summary>
    public void OnNetworkLoaded(RoadNetworkResource resource)
    {
        _network = resource.ToRoadNetwork();
        var network = _network;

        var roads = network.Roads
            .SelectMany(road => new[] { ToGodot(network.Node(road.A).Position), ToGodot(network.Node(road.B).Position) })
            .ToArray();
        EmitSignal(SignalName.RoadsChanged, roads);

        // The location resources are only handed on here, for the markers to show.
        var placed = resource.Nodes
            .Where(node => node?.Location is not null && network.Contains(new RoadNodeId(node.Id ?? "")))
            .ToList();
        EmitSignal(
            SignalName.LocationsPlaced,
            placed.Select(node => node.Position).ToArray(),
            new Array<LocationResource>(placed.Select(node => node.Location!)));

        _hovered = null;
        UpdateRoute();
    }

    public void OnBusSetup()
    {
        Publish(new WorldStateRequestedEvent());
        PublishRouteDestinations();
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            // Several answers can cross; only a newer world replaces the one held.
            case WorldStateChangedEvent state when state.Revision >= _revision:
                _world = state.World;
                _revision = state.Revision;
                UpdateRoute();
                break;
            case MapOptionsOfferedEvent offered:
                _options = offered.Options;
                _origin = _world is { } world ? PlayerLocation(world) : null;
                _journeyDestination = null;
                EmitSignal(SignalName.JourneyChanged, System.Array.Empty<Vector3>());
                PublishRouteDestinations();
                break;
            case MapOptionChosenEvent chosen:
                var route = Option(chosen.Index)?.Route(_origin);
                var journey = route is { } leg ? Segments(leg.From, leg.To).ToArray() : [];
                _journeyDestination = journey.Length > 0 ? route?.To : null;
                EmitSignal(SignalName.JourneyChanged, journey);
                PublishRouteDestinations();
                break;
        }
    }

    /// <summary>
    /// The option that is the story's choice <paramref name="index"/> is pointed at. Connect the markers'
    /// <c>OptionHovered</c> here.
    /// </summary>
    public void OnOptionHovered(int index)
    {
        _hovered = index;
        UpdateRoute();
    }

    /// <summary>
    /// The option <paramref name="index"/> is no longer pointed at. Connect the markers' <c>OptionUnhovered</c> here.
    /// One that is no longer the option pointed at, because the next one already is, changes nothing.
    /// </summary>
    public void OnOptionUnhovered(int index)
    {
        if (_hovered != index)
            return;
        _hovered = null;
        UpdateRoute();
    }

    private void UpdateRoute()
    {
        var leg = Leg();
        var route = leg is { } journey ? Segments(journey.From, journey.To).ToArray() : [];
        _previewDestination = route.Length > 0 ? leg?.To : null;
        EmitSignal(SignalName.RouteChanged, route);
        PublishRouteDestinations();
    }

    private void PublishRouteDestinations()
    {
        var destinations = ImmutableList<LocationId>.Empty;
        if (_previewDestination is { } preview) destinations = destinations.Add(preview);
        if (_journeyDestination is { } journey && !destinations.Contains(journey)) destinations = destinations.Add(journey);
        Publish(new MapRouteDestinationsChangedEvent(destinations));
    }

    /// <summary>Where the option pointed at goes from and to, from where the player is now.</summary>
    private (LocationId From, LocationId To)? Leg() =>
        _world is { } world && Option(_hovered) is { } option ? option.Route(PlayerLocation(world)) : null;

    private MapOption? Option(int? index) =>
        index is { } wanted ? _options.FirstOrDefault(option => option.Index == wanted) : null;

    /// <summary>The roads from one location to another, as pairs of points.</summary>
    private IEnumerable<Vector3> Segments(LocationId? from, LocationId to)
    {
        if (_network is not { } network || from is not { } start || network.RouteBetween(start, to) is not { } route)
            return [];

        return route
            .Zip(route.Skip(1))
            .SelectMany(pair => new[] { ToGodot(pair.First.Position), ToGodot(pair.Second.Position) });
    }

    private LocationId? PlayerLocation(GameWorld world)
    {
        try
        {
            return world.PlayerCharacter() is { } player ? world.LocationNow(player.Id) : null;
        }
        catch (Exception exception) when (exception is UnknownWorldIdException or UnsupportedWorldTypeException or InvalidOperationException)
        {
            GD.PushWarning($"{nameof(CityMapNode)} '{Name}' cannot tell where the player is: {exception.Message}");
            return null;
        }
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });

    private static Vector3 ToGodot(NumericsVector3 position) => new(position.X, position.Y, position.Z);
}
