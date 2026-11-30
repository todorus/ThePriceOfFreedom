#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Authoring;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// Shows a <see cref="RoadNetworkResource"/> in a 3D scene: roads as lines on the node's ground plane, a pin at
/// every location and the city limits as a cyan outline, and the network's mistakes as configuration warnings. Select
/// it to edit the network with the city map editor's tools in the 3D viewport. It watches every node and road of the
/// network, since <c>Changed</c> does not bubble. Its <see cref="LocationRegistry"/> lists the locations the city map
/// editor can place, and it warns when the map and the registry disagree. It only draws in the editor, where it also hands its network to
/// previews through <see cref="NetworkPreviewed"/>. At runtime it only hands its network to the game's display,
/// through <see cref="NetworkLoaded"/>, which draws the map its own way (see <c>CityMapNode</c>).
/// </summary>
[Tool]
[GlobalClass]
public partial class RoadNetworkNode : Node3D
{
    private static readonly Color RoadColor = new(0.85f, 0.85f, 0.9f);
    private static readonly Color LocationColor = new(1f, 0.6f, 0.15f);
    private static readonly Color LimitColor = new(0.3f, 0.85f, 1f);
    private const float PinHeight = 3f;

    /// <summary>The network, or one of its nodes or roads, changed; also raised when another network is assigned.</summary>
    [Signal] public delegate void NetworkChangedEventHandler();

    /// <summary>At runtime, once the node is ready: the network the game should show. Never raised in the editor.</summary>
    [Signal] public delegate void NetworkLoadedEventHandler(RoadNetworkResource network);

    /// <summary>
    /// In the editor, whenever the network or its city limits change and once it is shown: the network, for nodes
    /// that preview the map in the editor (such as the buildings). Never raised at runtime; see <see cref="NetworkLoaded"/>.
    /// </summary>
    [Signal] public delegate void NetworkPreviewedEventHandler(RoadNetworkResource network);

    private RoadNetworkResource? _network;
    private LocationRegistryResource? _locationRegistry;
    private readonly HashSet<Resource> _watched = new();
    private MeshInstance3D? _preview;
    private ImmediateMesh? _mesh;

    [ExportCategory("Network")]
    [Export]
    public RoadNetworkResource? Network
    {
        get => _network;
        set
        {
            if (ReferenceEquals(_network, value))
                return;
            _network = value;
            Rewatch();
        }
    }

    /// <summary>
    /// The game's locations: the ones the Location tool offers, and the ones that should all lie on the map. Use the
    /// same registry as the <c>GameWorldResource</c>.
    /// </summary>
    [ExportCategory("Locations")]
    [Export]
    public LocationRegistryResource? LocationRegistry
    {
        get => _locationRegistry;
        set
        {
            if (ReferenceEquals(_locationRegistry, value))
                return;
            _locationRegistry = value;
            Rewatch();
        }
    }

    public override void _EnterTree()
    {
        if (Engine.IsEditorHint() && _preview is null)
        {
            _mesh = new ImmediateMesh();
            _preview = new MeshInstance3D
            {
                Mesh = _mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                },
            };
            AddChild(_preview, false, InternalMode.Front);
        }
        Rewatch();
    }

    public override void _Ready()
    {
        if (!Engine.IsEditorHint() && _network is not null)
            EmitSignal(SignalName.NetworkLoaded, _network);
    }

    public override void _ExitTree() => Unwatch();

    public override string[] _GetConfigurationWarnings()
    {
        if (_network is null)
            return ["Assign a RoadNetworkResource to show and edit."];

        var network = _network.ToRoadNetwork();
        var warnings = network.Validate()
            .Concat(_network.ToCityLimits().Validate(network))
            .Select(warning => warning.Message);
        if (_locationRegistry is null)
            return warnings
                .Append("Assign a LocationRegistryResource, so the Location tool knows which locations to place.")
                .ToArray();
        var registered = _locationRegistry.Locations
            .Where(location => location is not null)
            .Select(location => new LocationId(location.Id ?? ""));
        return warnings
            .Concat(network.ValidateLocations(registered).Select(warning => warning.Message))
            .ToArray();
    }

    private void OnWatchedChanged() => Rewatch();

    /// <summary>Re-walks the network, since an edit can add or replace nodes and roads, and redraws it.</summary>
    private void Rewatch()
    {
        Unwatch();
        if (IsInsideTree() && _network is not null)
        {
            foreach (var resource in Walk(_network, _locationRegistry))
            {
                if (_watched.Add(resource))
                    resource.Changed += OnWatchedChanged;
            }
        }
        Redraw();
        UpdateConfigurationWarnings();
        EmitSignal(SignalName.NetworkChanged);
        if (Engine.IsEditorHint() && IsInsideTree() && _network is not null)
            EmitSignal(SignalName.NetworkPreviewed, _network);
    }

    private void Unwatch()
    {
        foreach (var resource in _watched)
        {
            if (IsInstanceValid(resource))
                resource.Changed -= OnWatchedChanged;
        }
        _watched.Clear();
    }

    private static IEnumerable<Resource> Walk(RoadNetworkResource network, LocationRegistryResource? registry)
    {
        if (registry is not null)
        {
            yield return registry;
            foreach (var location in registry.Locations.Where(location => location is not null))
                yield return location;
        }

        yield return network;
        foreach (var node in network.Nodes.Where(node => node is not null))
        {
            yield return node;
            if (node.Location is { } location)
                yield return location;
        }
        foreach (var road in network.Roads.Where(road => road is not null))
            yield return road;
    }

    private void Redraw()
    {
        if (_mesh is null)
            return;
        _mesh.ClearSurfaces();
        if (_network is null)
            return;
        var network = _network.ToRoadNetwork();
        var lines = network.Roads
            .SelectMany(road => new[] { (RoadColor, network.Node(road.A).Position), (RoadColor, network.Node(road.B).Position) })
            .Concat(network.Nodes
                .Where(node => node.Location is not null)
                .SelectMany(node => new[]
                {
                    (LocationColor, node.Position),
                    (LocationColor, node.Position + new System.Numerics.Vector3(0, PinHeight, 0)),
                }))
            .Concat(_network.ToCityLimits().Edges.SelectMany(edge => new[]
            {
                (LimitColor, new System.Numerics.Vector3(edge.Start.X, 0, edge.Start.Y)),
                (LimitColor, new System.Numerics.Vector3(edge.End.X, 0, edge.End.Y)),
            }))
            .ToList();
        // An empty surface is an error, so a network without roads or locations draws nothing at all.
        if (lines.Count == 0)
            return;

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (var (color, position) in lines)
        {
            _mesh.SurfaceSetColor(color);
            _mesh.SurfaceAddVertex(new Vector3(position.X, position.Y, position.Z));
        }
        _mesh.SurfaceEnd();
    }
}
