using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>Collects quads, each with a flat normal, into <see cref="MeshData"/>.</summary>
internal sealed class MeshBuffer
{
    private readonly ImmutableArray<Vector3>.Builder _vertices = ImmutableArray.CreateBuilder<Vector3>();
    private readonly ImmutableArray<Vector3>.Builder _normals = ImmutableArray.CreateBuilder<Vector3>();
    private readonly ImmutableArray<int>.Builder _indices = ImmutableArray.CreateBuilder<int>();

    /// <summary>The quad a, b, c, d (in order around it), wound to face <paramref name="normal"/>.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        var first = _vertices.Count;
        foreach (var corner in new[] { a, b, c, d })
        {
            _vertices.Add(corner);
            _normals.Add(normal);
        }

        // Clockwise seen from the front: the right-handed cross product points away from the normal.
        var counterClockwise = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0;
        int[] order = counterClockwise ? [0, 2, 1, 0, 3, 2] : [0, 1, 2, 0, 2, 3];
        foreach (var corner in order)
            _indices.Add(first + corner);
    }

    public MeshData ToMeshData() => new(_vertices.ToImmutable(), _normals.ToImmutable(), _indices.ToImmutable());
}
