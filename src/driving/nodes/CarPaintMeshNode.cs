#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Receives paint through a scene connection; keeps each instance's materials private.</summary>
[Tool]
[GlobalClass]
public partial class CarPaintMeshNode : MeshInstance3D
{
    private bool _privateMaterials;

    public void OnPaint(Color color)
    {
        if (Mesh is null)
            return;

        if (!_privateMaterials)
        {
            if (MaterialOverride is { } material)
                MaterialOverride = (Material)material.Duplicate();
            else
                for (var surface = 0; surface < Mesh.GetSurfaceCount(); surface++)
                    if (GetActiveMaterial(surface) is { } active)
                        SetSurfaceOverrideMaterial(surface, (Material)active.Duplicate());
            _privateMaterials = true;
        }

        if (MaterialOverride is StandardMaterial3D paint)
            Apply(paint, color);
        else if (MaterialOverride is null)
            for (var surface = 0; surface < Mesh.GetSurfaceCount(); surface++)
                if (GetSurfaceOverrideMaterial(surface) is StandardMaterial3D surfacePaint)
                    Apply(surfacePaint, color);
    }

    private static void Apply(StandardMaterial3D material, Color color)
    {
        material.AlbedoColor = color;
        material.Emission = color;
    }
}
