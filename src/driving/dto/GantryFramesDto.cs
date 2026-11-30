#nullable enable

using System.Linq;
using Godot;

namespace InteractiveFiction.Driving.Dto;

/// <summary>
/// Carries where every gantry along the highway stands down through the gantry prefab, from <c>GantriesNode</c> to the
/// parts that draw it, collide and hang its signs. Only travels inside the prefab.
/// </summary>
/// <remarks>
/// The prefab is instanced once, as a template; every gantry is that template moved. A node handed this dto finds
/// gantry <c>i</c>'s copy of itself at <c>Frames[i] * Transform</c> in its parent's space. <see cref="Into"/> passes it
/// on to the node's children, and <see cref="In"/> gives a part where each copy of it is, in its own space: what a
/// <c>MultiMesh</c> instance, a shape owner or a child wants.
/// </remarks>
public partial class GantryFramesDto : RefCounted
{
    /// <summary>How each gantry moves the template, in the space of the node it is handed to's parent.</summary>
    public Transform3D[] Frames { get; init; } = [];

    /// <summary>Picks each gantry's signs, one per frame.</summary>
    public int[] Seeds { get; init; } = [];

    /// <summary>The signs to pick from.</summary>
    public PackedScene?[] Signs { get; init; } = [];

    /// <summary>The frames as a node at <paramref name="local"/> in that parent passes them on to its own children.</summary>
    public GantryFramesDto Into(Transform3D local) => new() { Frames = In(local), Seeds = Seeds, Signs = Signs };

    /// <summary>Where every gantry's copy of a node at <paramref name="local"/> is, in the node's own space.</summary>
    public Transform3D[] In(Transform3D local)
    {
        var inverse = local.AffineInverse();
        return Frames.Select(frame => inverse * frame * local).ToArray();
    }
}
