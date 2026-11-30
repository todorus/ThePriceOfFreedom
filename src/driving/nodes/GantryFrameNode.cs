#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The root of a gantry prefab, or of one of its parts (a column, the span): it hands where every gantry stands on to
/// the parts under it. Connect <see cref="PlacedEventHandler"/> to <c>OnPlaced</c> of every part directly under it:
/// the drawn meshes, the solid base, the sign slots, and nested prefabs, whose own roots pass it on further.
/// </summary>
[GlobalClass]
public partial class GantryFrameNode : Node3D
{
    /// <summary>Where every gantry stands, in this node's own space. Connect the parts' <c>OnPlaced</c> here.</summary>
    [Signal] public delegate void PlacedEventHandler(GantryFramesDto frames);

    /// <summary>Where every gantry stands, in this node's parent's space.</summary>
    public void OnPlaced(GantryFramesDto frames) => EmitSignal(SignalName.Placed, frames.Into(Transform));
}
