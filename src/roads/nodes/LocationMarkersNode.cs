#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using Godot.Collections;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Dto;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Locations.Nodes;
using InteractiveFiction.Roads.Models;
using InteractiveFiction.World.Events;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// Places a <see cref="Marker"/> at every location of the map, and hands each one its location to show, and the
/// conversations and missions offered there. Every call to <see cref="OnLocationsPlaced"/> replaces the markers
/// placed before.
/// </summary>
/// <remarks>
/// While a story offers options on the map (<see cref="MapOptionsOfferedEvent"/>), each marker shows the options at its
/// location, and pressing one answers the offer with a <see cref="MapOptionChosenEvent"/>, once: nothing can be
/// pointed at until the next offer. While the story's dialog is in use (<see cref="MapOptionsWithdrawnEvent"/>)
/// nothing is offered. Only the markers of the locations with options, and of where the player is, show their head;
/// the others fade theirs out and keep only their dot. Once an option is picked, only the locations of its journey
/// stay shown, and where it takes the player stays lit until the next offer. <see cref="MapFocus"/> decides all of
/// this.
/// <para>
/// Every option offered is also listed beside the map (<see cref="ListedOptionsChangedEventHandler"/>). With the
/// mouse, the player points at an option by hovering its icon or its row in the list (<see cref="OnOptionHovered"/>),
/// and picks it by pressing it (<see cref="OnOptionPressed"/>). With the keys or a controller, <c>Up</c> or
/// <c>Left</c> and <c>Down</c> or <c>Right</c> step to the previous and next option in the list, and
/// <c>ui_accept</c> picks the option pointed at. The map and the list both show the one option pointed at. Whichever option is pointed at is passed on with
/// <see cref="OptionHoveredEventHandler"/> and <see cref="OptionUnhoveredEventHandler"/>, so its journey is drawn.
/// </para>
/// </remarks>
public partial class LocationMarkersNode : Node3D, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The option that is the story's choice <paramref name="index"/> is pointed at.</summary>
    [Signal] public delegate void OptionHoveredEventHandler(int index);

    /// <summary>The option that is the story's choice <paramref name="index"/> is no longer pointed at.</summary>
    [Signal] public delegate void OptionUnhoveredEventHandler(int index);

    /// <summary>
    /// The options to list beside the map: every option offered, the one pointed at looking hovered; empty while
    /// nothing is offered.
    /// </summary>
    [Signal] public delegate void ListedOptionsChangedEventHandler(MapOptionsDto options);

    private static readonly StringName Up = "Up";
    private static readonly StringName Down = "Down";
    private static readonly StringName Left = "Left";
    private static readonly StringName Right = "Right";
    private static readonly StringName Accept = "ui_accept";

    private readonly List<Node> _markers = new();
    private GameWorld? _world;
    private long _revision = -1;

    // Where the player's attention is; the offer is kept to answer it.
    private MapFocus _focus = MapFocus.Everything;
    private MapOptionsOfferedEvent? _offer;

    // A change asked for while one is being shown, such as the hover a removed icon ends: shown right after it.
    private MapFocus? _pending;
    private bool _showing;
    private ImmutableList<MapOptionView> _listed = ImmutableList<MapOptionView>.Empty;

    /// <summary>The marker scene: its root is a <see cref="LocationMarkerNode"/>, whose origin is placed at the location.</summary>
    [Export] public PackedScene? Marker { get; set; }

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new WorldStateRequestedEvent() });

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case WorldStateChangedEvent state when state.Revision >= _revision:
                _world = state.World;
                _revision = state.Revision;
                break;
            case MapOptionsOfferedEvent offered:
                Offer(offered);
                break;
            case MapOptionsWithdrawnEvent:
                _offer = null;
                Focus(focus => focus.Withdraw());
                break;
        }
    }

    private void Offer(MapOptionsOfferedEvent offered)
    {
        _offer = offered;
        foreach (var location in offered.Options.Select(option => option.Location).Distinct())
            if (!Markers().Any(marker => marker.LocationId == location.Value))
                GD.PushWarning($"{nameof(LocationMarkersNode)} '{Name}': the location '{location}' has no marker on the map, so its options cannot be picked.");
        var here = PlayerLocation();
        Focus(focus => focus.Offer(offered.Options, here));
    }

    /// <summary>Steps through the listed options with the keys or a controller, and picks the one pointed at.</summary>
    public override void _Process(double delta)
    {
        if (_offer is null || !_focus.IsOpen)
            return;

        var step = 0;
        if (Input.IsActionJustPressed(Up) || Input.IsActionJustPressed(Left))
            step--;
        if (Input.IsActionJustPressed(Down) || Input.IsActionJustPressed(Right))
            step++;

        if (step != 0)
            Focus(focus => focus.StepOption(step));
        else if (Input.IsActionJustPressed(Accept) && _focus.Pointed is { } pointed)
            Pick(pointed.Index);
    }

    /// <summary>
    /// Changes the focus, from the latest one asked for, and shows it. Showing it adds and removes icons, and Godot
    /// tells a hovered icon that the mouse left as it removes it: that change comes in while the markers are being
    /// updated. It is kept and shown once they are, never in the middle, so the update is never re-entered.
    /// </summary>
    private void Focus(Func<MapFocus, MapFocus> change)
    {
        var from = _pending ?? _focus;
        var focus = change(from);
        if (ReferenceEquals(focus, from))
            return;

        _pending = focus;
        if (_showing)
            return;

        _showing = true;
        try
        {
            while (_pending is { } next)
            {
                _pending = null;
                Show(next);
            }
        }
        finally
        {
            _showing = false;
        }
    }

    private void Show(MapFocus focus)
    {
        var before = _focus.Pointed?.Index;
        _focus = focus;

        foreach (var marker in Markers())
            Show(marker, instant: false);

        // The new option is pointed at before the old one is not, so the journey goes straight to it.
        var after = _focus.Pointed?.Index;
        if (after != before)
        {
            if (after is { } hovered)
                EmitSignal(SignalName.OptionHovered, hovered);
            if (before is { } unhovered)
                EmitSignal(SignalName.OptionUnhovered, unhovered);
        }

        var listed = _focus.Listed;
        if (!listed.SequenceEqual(_listed))
        {
            _listed = listed;
            EmitSignal(SignalName.ListedOptionsChanged, new MapOptionsDto { Value = listed });
        }
    }

    private void Show(LocationMarkerNode marker, bool instant)
    {
        var location = new LocationId(marker.LocationId);
        marker.SetDestination(_focus.IsDestination(location));
        marker.SetFocused(_focus.IsFocused(location));
        marker.ShowOptions(new MapOptionsDto { Value = _focus.ViewsAt(location) });
        marker.SetShown(_focus.IsShown(location), instant);
    }

    private IEnumerable<LocationMarkerNode> Markers() => _markers.OfType<LocationMarkerNode>();

    private LocationId? PlayerLocation()
    {
        if (_world is not { } world)
            return null;
        try
        {
            return world.PlayerCharacter() is { } player ? world.LocationNow(player.Id) : null;
        }
        catch (Exception exception) when (exception is UnknownWorldIdException or UnsupportedWorldTypeException or InvalidOperationException)
        {
            GD.PushWarning($"{nameof(LocationMarkersNode)} '{Name}' cannot tell where the player is: {exception.Message}");
            return null;
        }
    }

    /// <summary>Places a marker at each position, relative to this node, for the location at the same index.</summary>
    public void OnLocationsPlaced(Vector3[] positions, Array<LocationResource> locations)
    {
        foreach (var marker in _markers)
            marker.QueueFree();
        _markers.Clear();

        if (Marker is null)
        {
            GD.PushError($"{nameof(LocationMarkersNode)} '{Name}' has no {nameof(Marker)} scene to place.");
            return;
        }

        for (var i = 0; i < positions.Length && i < locations.Count; i++)
        {
            var marker = Marker.Instantiate<Node3D>();
            marker.Position = positions[i];
            AddChild(marker);
            _markers.Add(marker);
            if (marker is LocationMarkerNode locationMarker)
            {
                locationMarker.OptionHovered += OnOptionHovered;
                locationMarker.OptionUnhovered += OnOptionUnhovered;
                locationMarker.OptionPressed += OnOptionPressed;
                locationMarker.ShowLocation(locations[i]);
                Show(locationMarker, instant: true);
            }
            else
                GD.PushWarning($"{nameof(LocationMarkersNode)} '{Name}': the root of {Marker.ResourcePath} is not a {nameof(LocationMarkerNode)}.");
        }
    }

    /// <summary>
    /// The mouse entered the option that is the story's choice <paramref name="index"/>. The markers' icons tell this
    /// themselves; connect the list's <c>OptionHovered</c> here.
    /// </summary>
    public void OnOptionHovered(int index) => Focus(focus => focus.Hover(index));

    /// <summary>The mouse left the option <paramref name="index"/>. Connect the list's <c>OptionUnhovered</c> here.</summary>
    public void OnOptionUnhovered(int index) => Focus(focus => focus.Unhover(index));

    /// <summary>The player pressed the option <paramref name="index"/>. Connect the list's <c>OptionPressed</c> here.</summary>
    public void OnOptionPressed(int index) => Pick(index);

    /// <summary>Answers the offer with the option <paramref name="index"/>, if it is offered: pressed, or pointed at and confirmed.</summary>
    private void Pick(int index)
    {
        if (_offer is not { } offer || !_focus.Offered.Any(option => option.Index == index))
            return;

        // Waiting for the story before answering: nothing more can be picked until it offers again.
        _offer = null;
        Focus(focus => focus.Choose(index));
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new MapOptionChosenEvent(offer.StoryId, offer.Turn, index) });
    }
}
