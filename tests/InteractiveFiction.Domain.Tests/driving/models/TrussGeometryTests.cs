using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class TrussGeometryTests
{
    private static readonly TrussSettings Settings = new() { Length = 6, Width = 0.8f, Depth = 1, BayLength = 1 };
    private static readonly MeshData Mesh = TrussGeometry.Build(Settings);

    [Fact]
    public void The_truss_fills_its_bounds_and_never_reaches_past_them()
    {
        const float slack = 1e-4f;
        Assert.All(Mesh.Vertices, vertex =>
        {
            Assert.InRange(vertex.X, -Settings.Length / 2 - slack, Settings.Length / 2 + slack);
            Assert.InRange(vertex.Y, -Settings.Depth / 2 - slack, Settings.Depth / 2 + slack);
            Assert.InRange(vertex.Z, -Settings.Width / 2 - slack, Settings.Width / 2 + slack);
        });
        Assert.Equal(Settings.Length / 2, Mesh.Vertices.Max(vertex => vertex.X), 4);
        Assert.Equal(-Settings.Depth / 2, Mesh.Vertices.Min(vertex => vertex.Y), 4);
        Assert.Equal(Settings.Width / 2, Mesh.Vertices.Max(vertex => vertex.Z), 4);
    }

    [Fact]
    public void It_has_chords_ties_and_a_diagonal_on_every_face_of_every_bay()
    {
        // Every beam is six quads of four vertices: 4 chords, 4 ties at each of the 7 stations, 4 diagonals in each of 6 bays.
        Assert.Equal(6, Settings.Bays);
        Assert.Equal((4 + 4 * 7 + 4 * 6) * 6 * 4, Mesh.Vertices.Length);
    }

    [Fact]
    public void The_diagonals_zig_zag_from_bay_to_bay()
    {
        // Seen from above, the top face's diagonals run across, one way and then the other.
        var top = Mesh.Normals
            .Select((normal, index) => (normal, vertex: Mesh.Vertices[index]))
            .Where(pair => MathF.Abs(pair.normal.X) > 0.1f && MathF.Abs(pair.normal.Z) > 0.1f && pair.vertex.Y > 0.3f)
            .ToList();

        Assert.Contains(top, pair => pair.normal.X * pair.normal.Z > 0);
        Assert.Contains(top, pair => pair.normal.X * pair.normal.Z < 0);
    }

    [Fact]
    public void Every_face_is_wound_clockwise_seen_from_its_normal_and_normals_are_unit()
    {
        Assert.All(Mesh.Normals, normal => Assert.Equal(1, normal.Length(), 3));
        for (var i = 0; i < Mesh.Indices.Length; i += 3)
        {
            var (a, b, c) = (Mesh.Vertices[Mesh.Indices[i]], Mesh.Vertices[Mesh.Indices[i + 1]], Mesh.Vertices[Mesh.Indices[i + 2]]);
            var normal = Mesh.Normals[Mesh.Indices[i]];
            Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0);
        }
    }

    [Fact]
    public void Shorter_bays_give_more_of_them_and_even_a_short_truss_has_one()
    {
        Assert.True(TrussGeometry.Build(Settings with { BayLength = 0.5f }).Vertices.Length > Mesh.Vertices.Length);
        Assert.Equal(1, (Settings with { Length = 0.3f }).Sanitized().Bays);
        Assert.False(TrussGeometry.Build(Settings with { Length = 0.3f }).IsEmpty);
    }

    [Fact]
    public void Braces_are_never_thicker_than_the_chords()
    {
        var sanitized = (Settings with { ChordThickness = 0.1f, BraceThickness = 0.3f }).Sanitized();

        Assert.Equal(sanitized.ChordThickness, sanitized.BraceThickness);
    }
}
