using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class PieceGeometryTests
{
    private static readonly RouteSettings Settings = RouteSettings.Default;
    private static readonly HighwayLayout Layout = Settings.Layout.Sanitized();

    private static readonly RoutePlan Plan = RoutePlan.Create(4000, 1000, Settings.Junction.MinGap,
        [new(1000, ForkSide.Far), new(2500, ForkSide.Near)]);

    private static RouteNetwork Network(TravelDirection direction, params ForkSide[] forks)
    {
        var progress = RouteProgress.Start(Plan);
        var network = RouteGenerator.Start(progress, Settings, direction);
        foreach (var side in forks)
        {
            var fork = network.OpenFork!;
            (progress, _) = progress.Take(side);
            network = RouteGenerator.Take(network, Settings, progress, fork.Id, side);
        }

        return network;
    }

    private static HighwayChunk Whole(RoadPiece piece) => PieceGeometry.Build(piece, Layout, piece.From, piece.To);

    private static Vector2 Flat(Vector3 vertex) => new(vertex.X, vertex.Z);

    [Fact]
    public void A_plain_piece_lies_between_its_walls_like_the_highway_does()
    {
        var spine = SpineGenerator.Generate(new SpineSettings { Seed = 5, Length = 600 });
        var piece = new RoadPiece(0, new RoadFrame(spine, TravelDirection.Right), 100, 200,
            RoadPieces.Plain(Taper.Constant(0), 4, Layout));

        var chunk = Whole(piece);

        Assert.All(chunk.Road.Vertices.Select(v => spine.Project(Flat(v))), point =>
        {
            Assert.InRange(point.Distance, 99.9f, 200.1f);
            Assert.InRange(MathF.Abs(point.Offset), Layout.HalfWidth - 0.05f, Layout.HalfWidth + 0.05f);
        });
        Assert.All(chunk.Walls.Vertices.Select(v => spine.Project(Flat(v))), point =>
            Assert.InRange(MathF.Abs(point.Offset), Layout.HalfWidth - 0.05f, Layout.HalfWidth + Layout.WallThickness + 0.05f));
        Assert.All(chunk.Deck.Vertices, vertex => Assert.InRange(vertex.Y, -Layout.DeckDepth, 0));
        Assert.False(chunk.Lines.IsEmpty);
        Assert.False(chunk.Trim.IsEmpty);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Every_triangle_of_every_piece_faces_its_normal_clockwise_as_godot_draws_it(TravelDirection direction)
    {
        var network = Network(direction, ForkSide.Near, ForkSide.Far);

        foreach (var piece in network.Pieces)
        foreach (var (from, to) in PieceGeometry.Ranges(piece, 100))
        {
            var chunk = PieceGeometry.Build(piece, Layout, from, to);
            foreach (var mesh in new[] { chunk.Road, chunk.Walls, chunk.Lines, chunk.Deck, chunk.Trim })
            {
                Assert.Equal(0, mesh.Indices.Length % 3);
                for (var i = 0; i < mesh.Indices.Length; i += 3)
                {
                    var (a, b, c) = (mesh.Vertices[mesh.Indices[i]], mesh.Vertices[mesh.Indices[i + 1]], mesh.Vertices[mesh.Indices[i + 2]]);
                    var normal = mesh.Normals[mesh.Indices[i]];
                    Assert.Equal(1, normal.Length(), 0.001f);
                    Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), normal) <= 1e-6f);
                }
            }
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Past_the_nose_the_branches_road_surfaces_never_overlap(TravelDirection direction)
    {
        var network = Network(direction);
        var fork = network.OpenFork!;
        var near = network.Sections[fork.Near.Section];
        var far = network.Sections[fork.Far.Section];
        var halfRoad = near.Lanes * Layout.LaneWidth / 2 + Layout.ShoulderWidth;

        foreach (var (branch, other) in new[] { (near, far), (far, near) })
        foreach (var piece in network.Pieces.Where(piece => piece.Owner == branch.Id))
        foreach (var vertex in Whole(piece).Road.Vertices)
        {
            var onOther = other.Frame.Project(Flat(vertex));
            Assert.True(MathF.Abs(onOther.Offset) >= halfRoad - 0.05f, $"{onOther.Offset} m from the other branch's spine");
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Up_to_the_nose_one_surface_spans_both_branches_between_the_outer_walls(TravelDirection direction)
    {
        var network = Network(direction);
        var fork = network.OpenFork!;
        var zone = network.Pieces.Single(piece => piece.Frame == fork.Zone);
        var chunk = Whole(zone);

        Assert.Equal(0, zone.From);
        Assert.Equal(fork.ZoneNose, zone.To, 0.01f);
        var start = chunk.Road.Vertices.Select(v => fork.Zone.Project(Flat(v))).Where(p => p.Distance < 0.5f).ToList();
        Assert.Equal(Layout.HalfWidth, start.Max(p => p.Offset), 0.05f);
        Assert.Equal(-Layout.HalfWidth, start.Min(p => p.Offset), 0.05f);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void At_the_nose_the_walls_of_both_branches_meet(TravelDirection direction)
    {
        var network = Network(direction);
        var fork = network.OpenFork!;
        var near = network.Sections[fork.Near.Section];
        var far = network.Sections[fork.Far.Section];
        var reach = near.Reach(Layout);

        // The outer face of the near branch's upper wall against the far branch's lower one.
        var nearWall = near.Frame.PointAt(fork.Near.Nose, reach);
        var farWall = far.Frame.PointAt(fork.Far.Nose, -reach);

        Assert.True(Vector2.Distance(nearWall, farWall) < 0.4f, $"{Vector2.Distance(nearWall, farWall)} m apart");
    }

    private static (Fork Fork, RoadPiece Zone, NoseElement Nose, List<HighwayChunk> Built) Nose(TravelDirection direction)
    {
        var network = Network(direction);
        var fork = network.OpenFork!;
        var zone = network.Pieces.Single(piece => piece.Frame == fork.Zone);
        var nose = Assert.Single(zone.Elements.OfType<NoseElement>());
        var alone = zone with { Elements = [nose] };
        var built = PieceGeometry.Ranges(alone, 100).Select(range => PieceGeometry.Build(alone, Layout, range.From, range.To)).ToList();
        return (fork, zone, nose, built);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Where_the_branches_walls_meet_they_close_in_on_a_rounded_nose(TravelDirection direction)
    {
        var (fork, _, nose, built) = Nose(direction);

        // Across both walls, where they start: in the middle, just past the zone's nose, a wall thick in radius.
        Assert.InRange(nose.At, fork.ZoneNose, fork.ZoneNose + 1);
        Assert.InRange(nose.Offset, -0.05f, 0.05f);
        Assert.InRange(nose.Radius, Layout.WallThickness - 0.05f, Layout.WallThickness + 0.1f);
        var chunk = Assert.Single(built, chunk => !chunk.Walls.IsEmpty);

        var centre = fork.Zone.PointAt(nose.At, nose.Offset);
        var ahead = -fork.Zone.Forward(nose.At);
        Assert.All(chunk.Walls.Vertices, vertex =>
        {
            Assert.InRange(Vector2.Distance(Flat(vertex), centre), 0, nose.Radius + 0.01f);
            Assert.InRange(Vector2.Dot(Flat(vertex) - centre, ahead), -0.01f, nose.Radius + 0.01f);
            Assert.InRange(vertex.Y, 0, Layout.WallHeight);
        });
        Assert.Contains(chunk.Walls.Vertices, vertex => Vector2.Dot(Flat(vertex) - centre, ahead) > nose.Radius - 0.01f);
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void The_nose_meets_the_inner_faces_of_both_branches_walls_and_covers_their_ends(TravelDirection direction)
    {
        var (fork, _, nose, built) = Nose(direction);
        var network = Network(direction);
        var near = network.Sections[fork.Near.Section];
        var far = network.Sections[fork.Far.Section];
        var edge = near.Lanes * Layout.LaneWidth / 2 + Layout.ShoulderWidth;
        var vertices = built.SelectMany(chunk => chunk.Walls.Vertices).Select(Flat).ToList();
        var centre = fork.Zone.PointAt(nose.At, nose.Offset);
        var ahead = -fork.Zone.Forward(nose.At);

        // The near branch's upper wall and the far branch's lower one, where they start: the nose's sides end on their
        // inner faces, and the corners of their outer faces are behind its front.
        foreach (var (frame, at, inner) in new[] { (near.Frame, fork.Near.Nose, edge), (far.Frame, fork.Far.Nose, -edge) })
        {
            var face = frame.PointAt(at, inner);
            var gap = vertices.Min(vertex => Vector2.Distance(vertex, face));
            Assert.True(gap < 0.02f, $"The nose is {gap} m from a wall's inner face");
            var back = frame.PointAt(at, inner + MathF.Sign(inner) * Layout.WallThickness);
            Assert.True(Vector2.Distance(back, centre) < nose.Radius || Vector2.Dot(back - centre, ahead) < 0,
                "A wall's end sticks out of the nose");
        }
    }

    [Theory]
    [InlineData(ForkSide.Near)]
    [InlineData(ForkSide.Far)]
    public void A_branch_that_widens_opens_new_lanes_on_its_outer_side(ForkSide side)
    {
        var settings = Settings with { Junction = Settings.Junction with { MergeChance = 0 } };
        var progress = RouteProgress.Start(Plan);
        var network = RouteGenerator.Start(progress, settings, TravelDirection.Right);
        var fork = network.OpenFork!;
        (progress, _) = progress.Take(side);
        network = RouteGenerator.Take(network, settings, progress, fork.Id, side);

        var branch = network.Sections[fork.Branch(side).Section];
        var trunk = network.Sections.Values.Single(s => s.Role == SectionRole.Trunk && MathF.Abs(s.PathStart - branch.PathEnd) < 0.01f);
        var widening = network.Pieces.First(piece => piece.Owner == trunk.Id);
        var surface = Assert.IsType<SurfaceElement>(widening.Elements[0]);
        var edge = Layout.LaneCount / 2 * Layout.LaneWidth + Layout.ShoulderWidth;
        var g = side.Sign();

        // It starts as wide as the branch, beside the trunk's spine on the branch's side, and ends full width.
        Assert.Equal(g > 0 ? -edge : g * Layout.ShoulderWidth, surface.Low.At(0), 0.01f);
        Assert.Equal(g > 0 ? g * Layout.ShoulderWidth : edge, surface.High.At(0), 0.01f);
        Assert.Equal(-Layout.HalfWidth, surface.Low.At(widening.To), 0.01f);
        Assert.Equal(Layout.HalfWidth, surface.High.At(widening.To), 0.01f);
        var opened = g > 0 ? new[] { 2, 3 } : new[] { 0, 1 };
        Assert.All(opened, lane => Assert.Equal(widening.To, trunk.LaneStart(lane), 0.01f));
    }

    [Fact]
    public void The_fork_not_taken_is_walled_across_at_its_end()
    {
        var network = Network(TravelDirection.Right, ForkSide.Far);
        var fork = network.Forks.Values.First();
        var dead = network.Sections[fork.Near.Section];
        var cap = network.Pieces.Last(piece => piece.Owner == dead.Id);

        var chunk = Whole(cap);

        Assert.False(chunk.Walls.IsEmpty);
        var end = dead.Frame.PointAt(dead.Length, 0);
        Assert.All(chunk.Walls.Vertices, vertex =>
            Assert.InRange(Vector2.Dot(Flat(vertex) - end, dead.Frame.Forward(dead.Length)), -0.3f, Layout.WallThickness + 0.3f));
    }

    [Fact]
    public void A_piece_is_built_in_stretches_that_cover_it_end_to_end()
    {
        var piece = Network(TravelDirection.Right).Pieces[0];

        var ranges = PieceGeometry.Ranges(piece, 100).ToList();

        Assert.Equal(piece.From, ranges[0].From);
        Assert.Equal(piece.To, ranges[^1].To, 0.01f);
        Assert.All(ranges.Zip(ranges.Skip(1)), pair => Assert.Equal(pair.First.To, pair.Second.From));
    }
}
