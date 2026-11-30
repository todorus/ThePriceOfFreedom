#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// One part of a gantry prefab, drawn for every gantry along the highway at once: a <c>MultiMesh</c> with an instance
/// per gantry, set once when the gantries are placed (<see cref="OnPlaced"/>) and left alone after. In the editor it
/// shows the one instance the prefab is authored with, where the part stands; in the game it draws nothing until the
/// gantries are placed, so the template never shows on its own.
/// </summary>
[Tool]
[GlobalClass]
public partial class GantryMultiMeshNode : MultiMeshInstance3D
{
    public override void _Ready()
    {
        if (Multimesh is null)
            return;
        if (Engine.IsEditorHint())
        {
            if (Multimesh.InstanceCount == 0)
                Place([Transform3D.Identity]);
            return;
        }

        // The prefab's MultiMesh is shared by every instance of it; this one gets its own.
        Multimesh = (MultiMesh)Multimesh.Duplicate();
        Place([]);
    }

    /// <summary>Where every gantry stands. Connect the prefab root's <c>Placed</c> here.</summary>
    public void OnPlaced(GantryFramesDto frames)
    {
        if (Multimesh is null)
        {
            GD.PushWarning($"{nameof(GantryMultiMeshNode)} '{Name}' has no MultiMesh to draw the gantries with.");
            return;
        }

        Place(frames.In(Transform));
    }

    private void Place(Transform3D[] instances)
    {
        Multimesh.InstanceCount = 0;
        Multimesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
        Multimesh.InstanceCount = instances.Length;
        for (var i = 0; i < instances.Length; i++)
            Multimesh.SetInstanceTransform(i, instances[i]);
    }

    public override string[] _GetConfigurationWarnings() =>
        Multimesh?.Mesh is null ? ["Assign a MultiMesh with a mesh: the part of the gantry this draws."] : [];
}
