#if TOOLS
#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using InteractiveFiction.Locations.Authoring;

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// The city map editor's toolbar in the 3D viewport: one button per <see cref="Tool"/>, a list of the locations the
/// Location tool can place (handed over with <see cref="ShowLocations"/>), and a line on how to use the chosen tool.
/// It only reports what the designer picks.
/// </summary>
[Tool]
public partial class RoadNetworkToolbar : HBoxContainer
{
    /// <summary>What a click in the 3D viewport does while a road network is selected.</summary>
    public enum Tool
    {
        /// <summary>Drag a node to move it; other clicks select as usual.</summary>
        Select,
        /// <summary>Place road nodes.</summary>
        Node,
        /// <summary>Place the picked location at a node, or on a new node.</summary>
        Location,
        /// <summary>Build roads between nodes.</summary>
        Connect,
        /// <summary>Remove roads, locations, nodes and points of the city limits.</summary>
        Remove,
        /// <summary>Draw the city limits: add, insert and move their points.</summary>
        Limit,
    }

    [Signal] public delegate void ToolSelectedEventHandler(Tool tool);

    /// <summary>The location the Location tool places, or <c>null</c> once none is picked.</summary>
    [Signal] public delegate void LocationPickedEventHandler(LocationResource? location);

    private readonly ButtonGroup _group = new();
    private readonly OptionButton _picker = new()
    {
        CustomMinimumSize = new Vector2(160, 0),
        TooltipText = "The location the Location tool places, from the RoadNetworkNode's location registry.",
    };
    private IReadOnlyList<LocationResource> _locations = [];
    private LocationResource? _location;
    private readonly Label _hint = new() { VerticalAlignment = VerticalAlignment.Center };
    private Tool _tool = Tool.Select;

    public RoadNetworkToolbar()
    {
        AddChild(new VSeparator());
        AddTool(Tool.Select, "Select", "Drag a node to move it.");
        AddTool(Tool.Node, "Node", "Click the ground to place a road node. Shift+click also builds a road from the last node.");
        AddTool(Tool.Location, "Location", "Click a node to place the picked location there, or the ground to place it on a new node.");
        AddTool(Tool.Connect, "Connect", "Click a node, then another, to build a road between them. Keep clicking to continue the road; Esc or right-click stops.");
        AddTool(Tool.Remove, "Remove", "Click a road to remove it, a location to remove it from its node, a node to remove it and its roads, or a point of the city limits to remove it.");
        AddTool(Tool.Limit, "Limit", "Draw the city limits: click the ground to add a point, an edge to insert one, and drag a point to move it.");
        AddChild(_picker);
        AddChild(_hint);
        _picker.ItemSelected += OnLocationSelected;
        ShowHint();
    }

    private void AddTool(Tool tool, string text, string tooltip)
    {
        var button = new Button
        {
            Text = text,
            TooltipText = tooltip,
            ToggleMode = true,
            ButtonGroup = _group,
            ButtonPressed = tool == _tool,
            Flat = true,
        };
        button.Pressed += () => OnToolPressed(tool);
        AddChild(button);
    }

    private void OnToolPressed(Tool tool)
    {
        _tool = tool;
        ShowHint();
        EmitSignal(SignalName.ToolSelected, Variant.From(tool));
    }

    /// <summary>
    /// Offers these locations to the Location tool. The location picked stays picked while it is still offered;
    /// otherwise none is picked.
    /// </summary>
    public void ShowLocations(IEnumerable<LocationResource> locations)
    {
        _locations = locations.Where(location => location is not null).ToList();
        _picker.Clear();
        foreach (var location in _locations)
            _picker.AddItem(Describe(location));

        var kept = _location is null ? -1 : IndexOf(_location.Id);
        _picker.Selected = kept;
        Pick(kept >= 0 ? _locations[kept] : null);
    }

    private int IndexOf(string id)
    {
        for (var i = 0; i < _locations.Count; i++)
            if (_locations[i].Id == id)
                return i;
        return -1;
    }

    private void OnLocationSelected(long index) =>
        Pick(index >= 0 && index < _locations.Count ? _locations[(int)index] : null);

    private void Pick(LocationResource? location)
    {
        var changed = !ReferenceEquals(location, _location);
        _location = location;
        ShowHint();
        if (changed)
            EmitSignal(SignalName.LocationPicked, location is null ? default(Variant) : location);
    }

    private void ShowHint()
    {
        _picker.Visible = _tool == Tool.Location;
        var location = _location;
        _hint.Text = _tool switch
        {
            Tool.Select => "Drag a node to move it.",
            Tool.Node => "Click to place a node. Shift+click: also build a road from the last node.",
            Tool.Location when _locations.Count == 0 =>
                "No locations: assign a location registry to the RoadNetworkNode, or press Collect on it.",
            Tool.Location when location is null => "Pick the location to place.",
            Tool.Location => $"Click a node or the ground to place \"{Describe(location)}\".",
            Tool.Connect => "Click a node, then the next. Esc or right-click stops.",
            Tool.Remove => "Click a road, a location, a node or a point of the city limits to remove it.",
            Tool.Limit => "Click to add a point to the city limits, an edge to insert one. Drag a point to move it.",
            _ => "",
        };
    }

    private static string Describe(LocationResource location) =>
        string.IsNullOrEmpty(location.Name) ? location.Id : location.Name;
}
#endif
