using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class HighwayGeometryTests
{
    private static readonly HighwayLayout Layout = new() { LaneCount = 4, LaneWidth = 3, ShoulderWidth = 1, WallHeight = 1, WallThickness = 0.5f };
    private static readonly HighwaySpine Spine = SpineGenerator.Generate(new SpineSettings { Seed = 5, Length = 600 });

    private static IEnumerable<SpinePoint> Projected(MeshData mesh) =>
        mesh.Vertices.Select(vertex => Spine.Project(new Vector2(vertex.X, vertex.Z)));

    [Fact]
    public void The_stretches_cover_the_whole_highway_end_to_end()
    {
        var ranges = HighwayGeometry.Ranges(250, 100).ToList();

        Assert.Equal([(0f, 100f), (100f, 200f), (200f, 250f)], ranges);
    }

    [Fact]
    public void The_road_lies_flat_between_the_walls()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 100, 200);

        Assert.All(chunk.Road.Vertices, vertex => Assert.Equal(0, vertex.Y));
        Assert.All(Projected(chunk.Road), point =>
        {
            Assert.InRange(point.Distance, 99.9f, 200.1f);
            Assert.InRange(MathF.Abs(point.Offset), Layout.HalfWidth - 0.05f, Layout.HalfWidth + 0.05f);
        });
    }

    [Fact]
    public void The_walls_stand_beyond_the_shoulders()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 100, 200);

        Assert.All(chunk.Walls.Vertices, vertex => Assert.InRange(vertex.Y, 0, Layout.WallHeight));
        Assert.All(Projected(chunk.Walls), point =>
            Assert.InRange(MathF.Abs(point.Offset), Layout.HalfWidth - 0.05f, Layout.HalfWidth + Layout.WallThickness + 0.05f));
    }

    [Fact]
    public void Only_the_ends_of_the_highway_are_walled_across()
    {
        var middle = HighwayGeometry.Build(Spine, Layout, 100, 200);
        var first = HighwayGeometry.Build(Spine, Layout, 0, 100);
        var last = HighwayGeometry.Build(Spine, Layout, 500, Spine.Length);

        Assert.True(first.Walls.Vertices.Length > middle.Walls.Vertices.Length);
        Assert.True(last.Walls.Vertices.Length > middle.Walls.Vertices.Length);
        var behindStart = first.Walls.Vertices
            .Select(vertex => Vector2.Dot(new Vector2(vertex.X, vertex.Z) - Spine.PositionAt(0), Spine.TangentAt(0)))
            .Count(along => along < -Layout.WallThickness + 0.01f);
        Assert.True(behindStart > 0, "the cap stands behind the start of the highway");
    }

    [Fact]
    public void The_lines_mark_the_road_edges_and_the_lanes_just_above_the_road()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 100, 200);
        var offsets = Projected(chunk.Lines).Select(point => MathF.Round(point.Offset)).Distinct().Order();

        Assert.All(chunk.Lines.Vertices, vertex => Assert.Equal(HighwayGeometry.LineLift, vertex.Y));
        Assert.Equal([-6f, -3f, 0f, 3f, 6f], offsets);
    }

    [Fact]
    public void The_deck_hangs_below_the_road_out_to_the_walls_outer_faces()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 100, 200);
        var outer = Layout.HalfWidth + Layout.WallThickness;

        Assert.All(chunk.Deck.Vertices, vertex => Assert.InRange(vertex.Y, -Layout.DeckDepth, 0));
        Assert.Contains(chunk.Deck.Vertices, vertex => vertex.Y == -Layout.DeckDepth);
        Assert.All(Projected(chunk.Deck), point => Assert.InRange(MathF.Abs(point.Offset), 0, outer + 0.05f));
        Assert.Contains(Projected(chunk.Deck), point => MathF.Abs(point.Offset) > outer - 0.05f);
        Assert.Contains(chunk.Deck.Normals, normal => normal == -Vector3.UnitY);
    }

    [Fact]
    public void The_trim_runs_along_the_bottom_of_the_decks_sides_just_off_them()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 100, 200);
        var offset = Layout.HalfWidth + Layout.WallThickness + HighwayGeometry.TrimLift;

        Assert.All(chunk.Trim.Vertices, vertex => Assert.InRange(vertex.Y, -Layout.DeckDepth, -Layout.DeckDepth + Layout.TrimHeight));
        Assert.All(Projected(chunk.Trim), point => Assert.InRange(MathF.Abs(point.Offset), offset - 0.05f, offset + 0.05f));
        Assert.Contains(Projected(chunk.Trim), point => point.Offset < 0);
        Assert.Contains(Projected(chunk.Trim), point => point.Offset > 0);
    }

    [Fact]
    public void Only_the_ends_of_the_deck_are_closed_across()
    {
        var middle = HighwayGeometry.Build(Spine, Layout, 100, 200);
        var first = HighwayGeometry.Build(Spine, Layout, 0, 100);

        Assert.True(first.Deck.Vertices.Length > middle.Deck.Vertices.Length);
        Assert.Contains(first.Deck.Normals, normal =>
            Vector2.Dot(new Vector2(normal.X, normal.Z), Spine.TangentAt(0)) < -0.99f);
    }

    [Fact]
    public void Every_triangle_faces_its_normal_clockwise_as_godot_draws_it()
    {
        var chunk = HighwayGeometry.Build(Spine, Layout, 0, 100);

        foreach (var mesh in new[] { chunk.Road, chunk.Walls, chunk.Lines, chunk.Deck, chunk.Trim })
        {
            Assert.False(mesh.IsEmpty);
            Assert.Equal(0, mesh.Indices.Length % 3);
            for (var i = 0; i < mesh.Indices.Length; i += 3)
            {
                var (a, b, c) = (mesh.Vertices[mesh.Indices[i]], mesh.Vertices[mesh.Indices[i + 1]], mesh.Vertices[mesh.Indices[i + 2]]);
                var normal = mesh.Normals[mesh.Indices[i]];
                Assert.Equal(1, normal.Length(), 0.001f);
                Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0);
            }
        }
    }
}
