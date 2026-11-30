#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The solid part of a gantry prefab, such as a column's base: one body that holds <see cref="Shape"/> once for every
/// gantry along the highway, set when the gantries are placed (<see cref="OnPlaced"/>). In the editor it holds the
/// shape once, where the part stands; in the game it holds none until the gantries are placed, so the template never
/// gets in the way on its own.
/// </summary>
[Tool]
[GlobalClass]
public partial class GantrySolidNode : StaticBody3D
{
    private Shape3D? _shape;

    /// <summary>The shape of the part, centred on this body.</summary>
    [Export]
    public Shape3D? Shape
    {
        get => _shape;
        set
        {
            _shape = value;
            if (IsInsideTree() && Engine.IsEditorHint())
            {
                Place([Transform3D.Identity]);
                UpdateConfigurationWarnings();
            }
        }
    }

    public override void _Ready() => Place(Engine.IsEditorHint() ? [Transform3D.Identity] : []);

    /// <summary>Where every gantry stands. Connect the prefab root's <c>Placed</c> here.</summary>
    public void OnPlaced(GantryFramesDto frames) => Place(frames.In(Transform));

    private void Place(Transform3D[] instances)
    {
        foreach (var owner in GetShapeOwners())
            RemoveShapeOwner((uint)owner);
        if (Shape is null)
            return;
        foreach (var instance in instances)
        {
            var owner = CreateShapeOwner(this);
            ShapeOwnerAddShape(owner, Shape);
            ShapeOwnerSetTransform(owner, instance);
        }
    }

    public override string[] _GetConfigurationWarnings() =>
        Shape is null ? ["Assign the Shape the part collides with."] : [];
}
