#if TOOLS
#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Authoring;
using InteractiveFiction.Roads.Models;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// The city map editor. While a <see cref="RoadNetworkNode"/> is selected in a 3D scene, it shows the
/// <see cref="RoadNetworkToolbar"/> and turns clicks in the viewport into edits of the node's
/// <see cref="RoadNetworkResource"/>: placing nodes and locations on the node's ground plane, building roads,
/// moving and removing. Every edit is one undoable action. The rules of an edit live in <see cref="RoadNetwork"/>:
/// the editor applies the change to the runtime network and writes the difference back to the resources.
/// </summary>
[Tool]
public partial class RoadNetworkEditorPlugin : EditorPlugin
{
    private static readonly Color RoadColor = new(0.85f, 0.85f, 0.9f, 0.9f);
    private static readonly Color NodeColor = new(0.95f, 0.95f, 1f);
    private static readonly Color LocationColor = new(1f, 0.6f, 0.15f);
    private static readonly Color ActiveColor = new(0.3f, 0.85f, 1f);
    private static readonly Color RemoveColor = new(1f, 0.25f, 0.25f);
    private static readonly Color LimitColor = new(0.3f, 0.85f, 1f, 0.9f);

    private RoadNetworkToolbar? _toolbar;
    private RoadNetworkNode? _edited;
    private RoadNetworkToolbar.Tool _tool = RoadNetworkToolbar.Tool.Select;
    private LocationResource? _location;

    /// <summary>What the cursor points at, highlighted by the tools that act on it.</summary>
    private MapPick? _hover;
    private Vector2? _cursor;

    /// <summary>The node the next road starts from, while connecting.</summary>
    private RoadNodeId? _source;

    /// <summary>The node placed or clicked last with the Node tool; Shift+click builds a road from it.</summary>
    private RoadNodeId? _lastPlaced;

    /// <summary>The node being dragged and where it would land, while moving.</summary>
    private (RoadNodeId Node, NumericsVector3 Position)? _drag;

    /// <summary>The point of the city limits being dragged and where it would land, while moving it.</summary>
    private (int Index, NumericsVector2 Position)? _limitDrag;

    private static float PickRadius => 10f * EditorInterface.Singleton.GetEditorScale();

    public override void _EnterTree()
    {
        _toolbar = new RoadNetworkToolbar { Visible = false };
        _toolbar.ToolSelected += OnToolSelected;
        _toolbar.LocationPicked += OnLocationPicked;
        AddControlToContainer(CustomControlContainer.SpatialEditorMenu, _toolbar);
    }

    public override void _ExitTree()
    {
        Edit(null);
        if (_toolbar is null)
            return;
        _toolbar.ToolSelected -= OnToolSelected;
        _toolbar.LocationPicked -= OnLocationPicked;
        RemoveControlFromContainer(CustomControlContainer.SpatialEditorMenu, _toolbar);
        _toolbar.QueueFree();
        _toolbar = null;
    }

    public override bool _Handles(GodotObject @object) => @object is RoadNetworkNode;

    public override void _Edit(GodotObject? @object) => Edit(@object as RoadNetworkNode);

    public override void _MakeVisible(bool visible)
    {
        if (_toolbar is not null)
            _toolbar.Visible = visible;
        if (!visible)
            Edit(null);
    }

    private void Edit(RoadNetworkNode? node)
    {
        if (ReferenceEquals(node, _edited))
            return;
        if (_edited is not null && IsInstanceValid(_edited))
            _edited.NetworkChanged -= OnNetworkChanged;
        _edited = node;
        if (_edited is not null)
            _edited.NetworkChanged += OnNetworkChanged;
        ShowLocations();
        ResetGesture();
    }

    /// <summary>The locations of the edited node's registry, the only ones the Location tool offers.</summary>
    private IEnumerable<LocationResource> RegisteredLocations() =>
        _edited is not null && IsInstanceValid(_edited) && _edited.LocationRegistry is { } registry
            ? registry.Locations.Where(location => location is not null)
            : [];

    private void ShowLocations() => _toolbar?.ShowLocations(RegisteredLocations());

    private void OnToolSelected(RoadNetworkToolbar.Tool tool)
    {
        _tool = tool;
        ResetGesture();
    }

    private void OnLocationPicked(LocationResource? location) => _location = location;

    /// <summary>
    /// The network or its location registry changed, also by undo, the Inspector or Collect, so the overlay and the
    /// Location tool's list must show it again.
    /// </summary>
    private void OnNetworkChanged()
    {
        ShowLocations();
        UpdateOverlays();
    }

    private void ResetGesture()
    {
        _hover = null;
        _source = null;
        _lastPlaced = null;
        _drag = null;
        _limitDrag = null;
        UpdateOverlays();
    }

    public override int _Forward3DGuiInput(Camera3D viewportCamera, InputEvent @event)
    {
        if (_edited is null || !IsInstanceValid(_edited) || _edited.Network is not { } resource)
            return (int)AfterGuiInput.Pass;

        switch (@event)
        {
            case InputEventMouseMotion motion:
                return OnMotion(viewportCamera, resource, motion.Position);

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                return OnClick(viewportCamera, resource, press.Position, press.ShiftPressed);

            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                if (_drag is { } drag)
                {
                    _drag = null;
                    Apply(resource, "Move Road Node", network =>
                        network.Contains(drag.Node) ? network.MoveNode(drag.Node, drag.Position) : network);
                    return (int)AfterGuiInput.Stop;
                }
                if (_limitDrag is { } limitDrag)
                {
                    _limitDrag = null;
                    ApplyLimits(resource, "Move City Limit Point", limits =>
                        limitDrag.Index < limits.Points.Count ? limits.Move(limitDrag.Index, limitDrag.Position) : limits);
                    return (int)AfterGuiInput.Stop;
                }
                return Consumes() ? (int)AfterGuiInput.Stop : (int)AfterGuiInput.Pass;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } when _source is not null:
                _source = null;
                UpdateOverlays();
                return (int)AfterGuiInput.Stop;

            case InputEventKey { Keycode: Key.Escape, Pressed: true } when _source is not null || _drag is not null || _limitDrag is not null:
                _source = null;
                _drag = null;
                _limitDrag = null;
                UpdateOverlays();
                return (int)AfterGuiInput.Stop;
        }
        return (int)AfterGuiInput.Pass;
    }

    /// <summary>Whether the tool takes every left click, so the editor neither selects nor box-selects meanwhile.</summary>
    private bool Consumes() => _tool != RoadNetworkToolbar.Tool.Select;

    private int OnMotion(Camera3D camera, RoadNetworkResource resource, Vector2 cursor)
    {
        _cursor = cursor;
        if (_drag is { } drag)
        {
            if (Ground(camera, cursor) is { } position)
                _drag = (drag.Node, position);
            UpdateOverlays();
            return (int)AfterGuiInput.Stop;
        }
        if (_limitDrag is { } limitDrag)
        {
            if (Ground(camera, cursor) is { } position)
                _limitDrag = (limitDrag.Index, Flat(position));
            UpdateOverlays();
            return (int)AfterGuiInput.Stop;
        }

        var hover = HoverAt(camera, resource, cursor);
        if (hover != _hover || _source is not null)
        {
            _hover = hover;
            UpdateOverlays();
        }
        return (int)AfterGuiInput.Pass;
    }

    private int OnClick(Camera3D camera, RoadNetworkResource resource, Vector2 cursor, bool shift)
    {
        var network = resource.ToRoadNetwork();
        var pick = HoverAt(camera, resource, cursor);
        switch (_tool)
        {
            case RoadNetworkToolbar.Tool.Select:
                if (pick is not NodePick grabbed)
                    return (int)AfterGuiInput.Pass;
                _drag = (grabbed.Node, network.Node(grabbed.Node).Position);
                break;

            case RoadNetworkToolbar.Tool.Node:
                PlaceNode(camera, resource, network, pick, cursor, shift);
                break;

            case RoadNetworkToolbar.Tool.Location:
                PlaceLocation(camera, resource, pick, cursor);
                break;

            case RoadNetworkToolbar.Tool.Connect:
                Connect(resource, network, pick);
                break;

            case RoadNetworkToolbar.Tool.Remove:
                Remove(resource, network, pick);
                break;

            case RoadNetworkToolbar.Tool.Limit:
                DrawLimit(camera, resource, pick, cursor);
                break;
        }
        _hover = null;
        UpdateOverlays();
        return (int)AfterGuiInput.Stop;
    }

    private void PlaceNode(Camera3D camera, RoadNetworkResource resource, RoadNetwork network, MapPick? pick, Vector2 cursor, bool shift)
    {
        if (pick is NodePick clicked)
        {
            _lastPlaced = clicked.Node;
            return;
        }
        if (Ground(camera, cursor) is not { } position)
            return;

        var node = new RoadNode(NewId(), position);
        var from = shift && _lastPlaced is { } last && network.Contains(last) ? last : (RoadNodeId?)null;
        Apply(resource, from is null ? "Add Road Node" : "Add Road Node and Road", current =>
        {
            var added = current.AddNode(node);
            return from is { } start && added.Contains(start) ? added.Connect(start, node.Id) : added;
        });
        _lastPlaced = node.Id;
    }

    private void PlaceLocation(Camera3D camera, RoadNetworkResource resource, MapPick? pick, Vector2 cursor)
    {
        if (_location is null)
            return;
        var location = new LocationId(_location.Id ?? "");
        switch (pick)
        {
            case NodePick clicked:
                Apply(resource, "Place Location", current => current.Tag(clicked.Node, location));
                break;
            case null when Ground(camera, cursor) is { } position:
                var node = new RoadNode(NewId(), position) { Location = location };
                Apply(resource, "Place Location", current => current.AddNode(node));
                break;
        }
    }

    private void Connect(RoadNetworkResource resource, RoadNetwork network, MapPick? pick)
    {
        if (pick is not NodePick clicked)
        {
            _source = null;
            return;
        }
        if (_source is { } source && source != clicked.Node && network.Contains(source))
            Apply(resource, "Build Road", current => current.Connect(source, clicked.Node));
        _source = clicked.Node;
    }

    private void Remove(RoadNetworkResource resource, RoadNetwork network, MapPick? pick)
    {
        switch (pick)
        {
            case NodePick clicked when network.Node(clicked.Node).Location is not null:
                Apply(resource, "Remove Location", current => current.Untag(clicked.Node));
                break;
            case NodePick clicked:
                Apply(resource, "Remove Road Node", current => current.RemoveNode(clicked.Node));
                break;
            case RoadPick clicked:
                Apply(resource, "Remove Road", current => current.RemoveRoad(clicked.Road.A, clicked.Road.B));
                break;
            case LimitPointPick clicked:
                ApplyLimits(resource, "Remove City Limit Point", limits => limits.Remove(clicked.Index));
                break;
        }
    }

    /// <summary>
    /// A click with the Limit tool: on a point it starts dragging it, on an edge it inserts a point there, and on
    /// the ground it adds a point after the last.
    /// </summary>
    private void DrawLimit(Camera3D camera, RoadNetworkResource resource, MapPick? pick, Vector2 cursor)
    {
        if (pick is LimitPointPick grabbed)
        {
            _limitDrag = (grabbed.Index, resource.ToCityLimits().Points[grabbed.Index]);
            return;
        }
        if (Ground(camera, cursor) is not { } position)
            return;
        var point = Flat(position);
        if (pick is LimitEdgePick edge)
            ApplyLimits(resource, "Insert City Limit Point", limits => limits.Insert(edge.Index + 1, point));
        else
            ApplyLimits(resource, "Add City Limit Point", limits => limits.Add(point));
    }

    /// <summary>Applies a change to the city limits as one undoable action.</summary>
    private void ApplyLimits(RoadNetworkResource resource, string name, Func<CityLimits, CityLimits> change)
    {
        var after = change(resource.ToCityLimits()).Points.Select(point => new Vector2(point.X, point.Y)).ToArray();
        if (after.SequenceEqual(resource.Limits))
            return;
        var undo = GetUndoRedo();
        undo.CreateAction(name, UndoRedo.MergeMode.Disable, resource);
        undo.AddDoProperty(resource, RoadNetworkResource.PropertyName.Limits, after);
        undo.AddUndoProperty(resource, RoadNetworkResource.PropertyName.Limits, resource.Limits);
        undo.CommitAction();
    }

    /// <summary>
    /// What the cursor points at for the tool in use: the Limit tool only sees the city limits, the Remove tool
    /// the network first and then the limits' points, the other tools only the network.
    /// </summary>
    private MapPick? HoverAt(Camera3D camera, RoadNetworkResource resource, Vector2 cursor) => _tool switch
    {
        RoadNetworkToolbar.Tool.Limit => PickLimit(camera, resource.ToCityLimits(), cursor, edges: true),
        RoadNetworkToolbar.Tool.Remove => Pick(camera, resource.ToRoadNetwork(), cursor)
            ?? PickLimit(camera, resource.ToCityLimits(), cursor, edges: false),
        _ => Pick(camera, resource.ToRoadNetwork(), cursor),
    };

    private MapPick? PickLimit(Camera3D camera, CityLimits limits, Vector2 cursor, bool edges) =>
        MapPicker.PickLimit(
            ProjectLimits(camera, limits).Select(point => point is { } at ? new NumericsVector2(at.X, at.Y) : (NumericsVector2?)null).ToList(),
            new NumericsVector2(cursor.X, cursor.Y),
            PickRadius,
            edges);

    /// <summary>Where each point of the limits appears in the viewport, or <c>null</c> for one behind the camera.</summary>
    private List<Vector2?> ProjectLimits(Camera3D camera, CityLimits limits) =>
        limits.Points
            .Select(point => _edited!.ToGlobal(new Vector3(point.X, 0, point.Y)))
            .Select(global => camera.IsPositionBehind(global) ? (Vector2?)null : camera.UnprojectPosition(global))
            .ToList();

    private static NumericsVector2 Flat(NumericsVector3 position) => new(position.X, position.Z);

    private static RoadNodeId NewId() => new(Guid.NewGuid().ToString());

    /// <summary>
    /// Applies a change to the network as one undoable action. Nodes and roads the change leaves as they were keep
    /// their resources; changed and new ones get new resources, and roads to a changed node are rebuilt.
    /// </summary>
    private void Apply(RoadNetworkResource resource, string name, Func<RoadNetwork, RoadNetwork> change)
    {
        var after = change(resource.ToRoadNetwork());

        var existingNodes = new System.Collections.Generic.Dictionary<RoadNodeId, RoadNodeResource>();
        foreach (var node in resource.Nodes.Where(node => node is not null))
            existingNodes.TryAdd(new RoadNodeId(node.Id ?? ""), node);
        // The registry's resources come first, so a placed location always points at the registered one.
        var locations = RegisteredLocations()
            .Concat(resource.Nodes.Where(node => node is not null).Select(node => node.Location))
            .Append(_location)
            .OfType<LocationResource>()
            .GroupBy(location => location.Id ?? "")
            .ToDictionary(group => group.Key, group => group.First());

        var undo = GetUndoRedo();
        undo.CreateAction(name, UndoRedo.MergeMode.Disable, resource);

        var nodes = new Array<RoadNodeResource>();
        var byId = new System.Collections.Generic.Dictionary<RoadNodeId, RoadNodeResource>();
        foreach (var node in after.Nodes)
        {
            var position = ToGodot(node.Position);
            var location = node.Location is { } id ? locations.GetValueOrDefault(id.Value) : null;
            // A changed node gets a new resource rather than a changed one, so every edit is a swap of the
            // network's two arrays: one object, one undo history, and undo needs nothing but the old arrays.
            if (!existingNodes.TryGetValue(node.Id, out var kept)
                || kept.Position != position
                || !ReferenceEquals(kept.Location, location))
                kept = new RoadNodeResource { Id = node.Id.Value, Position = position, Location = location };
            nodes.Add(kept);
            byId[node.Id] = kept;
        }

        var existingRoads = resource.Roads.Where(road => road is not null).ToList();
        var roads = new Array<RoadResource>();
        foreach (var road in after.Roads)
        {
            var from = byId[road.A];
            var to = byId[road.B];
            roads.Add(existingRoads.FirstOrDefault(existing =>
                    (ReferenceEquals(existing.From, from) && ReferenceEquals(existing.To, to))
                    || (ReferenceEquals(existing.From, to) && ReferenceEquals(existing.To, from)))
                ?? new RoadResource { From = from, To = to });
        }

        if (!SameItems(nodes, resource.Nodes))
        {
            undo.AddDoProperty(resource, RoadNetworkResource.PropertyName.Nodes, nodes);
            undo.AddUndoProperty(resource, RoadNetworkResource.PropertyName.Nodes, resource.Nodes);
        }
        if (!SameItems(roads, resource.Roads))
        {
            undo.AddDoProperty(resource, RoadNetworkResource.PropertyName.Roads, roads);
            undo.AddUndoProperty(resource, RoadNetworkResource.PropertyName.Roads, resource.Roads);
        }
        undo.CommitAction();
    }

    private static bool SameItems<[MustBeVariant] T>(Array<T> first, Array<T> second) where T : GodotObject =>
        first.Count == second.Count && first.Zip(second).All(pair => ReferenceEquals(pair.First, pair.Second));

    /// <summary>Where the ray under the cursor meets the map's ground plane, relative to the map node.</summary>
    private NumericsVector3? Ground(Camera3D camera, Vector2 cursor)
    {
        var plane = new Plane(_edited!.GlobalBasis.Y.Normalized(), _edited.GlobalPosition);
        if (plane.IntersectsRay(camera.ProjectRayOrigin(cursor), camera.ProjectRayNormal(cursor)) is not { } hit)
            return null;
        var local = _edited.ToLocal(hit);
        return new NumericsVector3(local.X, 0, local.Z);
    }

    private MapPick? Pick(Camera3D camera, RoadNetwork network, Vector2 cursor) =>
        MapPicker.Pick(
            Project(camera, network).ToDictionary(pair => pair.Key, pair => new NumericsVector2(pair.Value.X, pair.Value.Y)),
            network.Roads,
            new NumericsVector2(cursor.X, cursor.Y),
            PickRadius);

    /// <summary>Where each node in front of the camera appears in the viewport.</summary>
    private System.Collections.Generic.Dictionary<RoadNodeId, Vector2> Project(Camera3D camera, RoadNetwork network)
    {
        var screen = new System.Collections.Generic.Dictionary<RoadNodeId, Vector2>();
        foreach (var node in network.Nodes)
        {
            var global = _edited!.ToGlobal(ToGodot(node.Position));
            if (!camera.IsPositionBehind(global))
                screen[node.Id] = camera.UnprojectPosition(global);
        }
        return screen;
    }

    private static Vector3 ToGodot(NumericsVector3 position) => new(position.X, position.Y, position.Z);

    public override void _Forward3DDrawOverViewport(Control viewportControl)
    {
        if (_edited is null || !IsInstanceValid(_edited) || _edited.Network is not { } resource)
            return;
        if (CameraOf(viewportControl) is not { } camera)
            return;

        var network = resource.ToRoadNetwork();
        if (_drag is { } drag && network.Contains(drag.Node))
            network = network.MoveNode(drag.Node, drag.Position);
        var screen = Project(camera, network);
        var scale = EditorInterface.Singleton.GetEditorScale();

        var limits = resource.ToCityLimits();
        if (_limitDrag is { } limitDrag && limitDrag.Index < limits.Points.Count)
            limits = limits.Move(limitDrag.Index, limitDrag.Position);
        DrawLimits(viewportControl, camera, limits, scale);

        foreach (var road in network.Roads)
        {
            if (!screen.TryGetValue(road.A, out var a) || !screen.TryGetValue(road.B, out var b))
                continue;
            var removing = _tool == RoadNetworkToolbar.Tool.Remove && _hover is RoadPick hovered && hovered.Road == road;
            viewportControl.DrawLine(a, b, removing ? RemoveColor : RoadColor, (removing ? 4 : 2) * scale, true);
        }

        if (_tool == RoadNetworkToolbar.Tool.Connect && _source is { } source
            && screen.TryGetValue(source, out var start) && _cursor is { } cursor)
            viewportControl.DrawDashedLine(start, cursor, ActiveColor, 2 * scale, 6 * scale);

        var names = resource.Nodes
            .Where(node => node?.Location is not null)
            .GroupBy(node => node.Id ?? "")
            .ToDictionary(group => group.Key, group => group.First().Location!);
        var font = viewportControl.GetThemeDefaultFont();
        var fontSize = viewportControl.GetThemeDefaultFontSize();

        foreach (var node in network.Nodes)
        {
            if (!screen.TryGetValue(node.Id, out var point))
                continue;
            var isLocation = node.Location is not null;
            var hovered = _hover is NodePick pick && pick.Node == node.Id;
            var color = _tool == RoadNetworkToolbar.Tool.Remove && hovered ? RemoveColor
                : isLocation ? LocationColor
                : NodeColor;
            var radius = (isLocation ? 7 : 5) * scale;
            viewportControl.DrawCircle(point, radius, color, true, -1, true);
            if (node.Id == _source || (hovered && _tool != RoadNetworkToolbar.Tool.Remove))
                viewportControl.DrawArc(point, radius + 4 * scale, 0, Mathf.Tau, 24, ActiveColor, 2 * scale, true);
            if (isLocation)
            {
                var text = names.TryGetValue(node.Id.Value, out var location) && !string.IsNullOrEmpty(location.Name)
                    ? location.Name
                    : node.Location!.Value.Value;
                var at = point + new Vector2(radius + 4 * scale, fontSize * 0.35f);
                viewportControl.DrawString(font, at + Vector2.One, text, HorizontalAlignment.Left, -1, fontSize, Colors.Black);
                viewportControl.DrawString(font, at, text, HorizontalAlignment.Left, -1, fontSize, LocationColor);
            }
        }
    }

    /// <summary>
    /// The city limits as a dashed outline with a square per point. With the Limit tool the hovered point or edge
    /// lights up; with the Remove tool the hovered point turns red.
    /// </summary>
    private void DrawLimits(Control viewportControl, Camera3D camera, CityLimits limits, float scale)
    {
        var points = ProjectLimits(camera, limits);
        if (points.Count >= 2)
        {
            for (var index = 0; index < points.Count; index++)
            {
                // An open outline of two points has one edge, not the same edge twice.
                if (points.Count == 2 && index == 1)
                    break;
                if (points[index] is not { } start || points[(index + 1) % points.Count] is not { } end)
                    continue;
                var hovered = _tool == RoadNetworkToolbar.Tool.Limit && _hover is LimitEdgePick edge && edge.Index == index;
                viewportControl.DrawDashedLine(start, end, hovered ? ActiveColor : LimitColor, (hovered ? 3 : 2) * scale, 8 * scale);
            }
        }

        var half = 4 * scale;
        for (var index = 0; index < points.Count; index++)
        {
            if (points[index] is not { } point)
                continue;
            var hovered = _hover is LimitPointPick pick && pick.Index == index;
            var color = hovered && _tool == RoadNetworkToolbar.Tool.Remove ? RemoveColor
                : hovered || _limitDrag?.Index == index ? ActiveColor
                : LimitColor;
            viewportControl.DrawRect(new Rect2(point - new Vector2(half, half), new Vector2(2 * half, 2 * half)), color);
        }
    }

    /// <summary>
    /// The camera of the 3D viewport the overlay covers. The editor can show up to four viewports, and draws the
    /// overlay of each separately.
    /// </summary>
    private static Camera3D? CameraOf(Control overlay)
    {
        var host = overlay.GetParent();
        for (var index = 0; index < 4; index++)
        {
            var viewport = EditorInterface.Singleton.GetEditorViewport3D(index);
            if (viewport is not null && host is not null && host.IsAncestorOf(viewport))
                return viewport.GetCamera3D();
        }
        return EditorInterface.Singleton.GetEditorViewport3D(0)?.GetCamera3D();
    }
}
#endif
