#nullable enable

using System.Linq;
using Godot;
using InteractiveFiction.Driving.Models;
using NVector3 = System.Numerics.Vector3;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Turns the driving models' <see cref="MeshData"/> into Godot meshes.</summary>
public static class MeshDataExtensions
{
    /// <summary>Adds <paramref name="data"/> to <paramref name="mesh"/> as a surface of its own, unless it is empty.</summary>
    public static void AddSurface(this ArrayMesh mesh, MeshData data, Material? material = null)
    {
        if (data.IsEmpty)
            return;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = data.Vertices.Select(ToGodot).ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = data.Normals.Select(ToGodot).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = data.Indices.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        if (material is not null)
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
    }

    public static Vector3 ToGodot(this NVector3 vector) => new(vector.X, vector.Y, vector.Z);
}
