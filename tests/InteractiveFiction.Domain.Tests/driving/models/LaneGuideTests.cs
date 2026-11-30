using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class LaneGuideTests
{
    private static readonly RouteSettings Settings = RouteSettings.Default;
    private static readonly GuidanceSettings Guidance = new();

    private static RouteNetwork Network(ForkSide correct, TravelDirection direction = TravelDirection.Right) =>
        RouteGenerator.Start(
            RouteProgress.Start(RoutePlan.Create(4000, 1000, Settings.Junction.MinGap, [new(1500, correct)])),
            Settings, direction);

    private static Vector2 Flat(Vector3 vertex) => new(vertex.X, vertex.Z);

    [Theory]
    [InlineData(ForkSide.Far, TravelDirection.Right)]
    [InlineData(ForkSide.Near, TravelDirection.Right)]
    [InlineData(ForkSide.Far, TravelDirection.Left)]
    [InlineData(ForkSide.Near, TravelDirection.Left)]
    public void Chevrons_lie_in_the_lanes_of_the_correct_branch_from_the_lead_into_the_branch(
        ForkSide correct, TravelDirection direction)
    {
        var network = Network(correct, direction);
        var fork = network.OpenFork!;
        var parent = network.Sections[fork.Parent];
        var branch = network.Sections[fork.Branch(correct).Section];
        var other = network.Sections[fork.Branch(correct.Other()).Section];
        var width = Settings.Layout.LaneWidth;

        var chevrons = LaneGuide.Chevrons(network, fork, Guidance);

        Assert.False(chevrons.Mesh.IsEmpty);
        Assert.Equal(chevrons.Mesh.Vertices.Length, chevrons.Along.Length);
        Assert.Equal(chevrons.Mesh.Vertices.Length, chevrons.Edges.Length);
        Assert.InRange(chevrons.Along.Min(), LaneGuide.Start(fork, Guidance) - Guidance.Length, LaneGuide.Start(fork, Guidance) + Guidance.Spacing);
        Assert.InRange(chevrons.Along.Max(), LaneGuide.End(network, fork, Guidance) - Guidance.Spacing, LaneGuide.End(network, fork, Guidance));

        foreach (var vertex in chevrons.Mesh.Vertices)
        {
            var point = Flat(vertex);
            Assert.Equal(LaneGuide.Lift, vertex.Y);
            var onTrunk = parent.Frame.Project(point);
            if (onTrunk.Distance < parent.Length - Guidance.Length)
            {
                // On the trunk: inside the correct half of its lanes, not on its edge lines.
                Assert.InRange(onTrunk.Offset * correct.Sign(), 0.05f, 2 * width - 0.05f);
                continue;
            }

            // Where the branches part and beyond: on the correct branch's lanes, never on the other's.
            Assert.True(MathF.Abs(branch.Frame.Project(point).Offset) <= width - 0.05f, "on the correct branch's lanes");
            Assert.True(MathF.Abs(other.Frame.Project(point).Offset) >= width - 0.05f, "never on the other branch's lanes");
        }
    }

    [Theory]
    [InlineData(TravelDirection.Right)]
    [InlineData(TravelDirection.Left)]
    public void Chevrons_point_the_way_the_journey_runs(TravelDirection direction)
    {
        var network = Network(ForkSide.Far, direction);
        var fork = network.OpenFork!;
        var parent = network.Sections[fork.Parent];
        var chevrons = LaneGuide.Chevrons(network, fork, Guidance);
        var vertices = chevrons.Mesh.Vertices;

        // Every arm is a quad, its corners in order: tail's back, tip's back, tip, tail.
        for (var quad = 0; quad < vertices.Length / 4; quad++)
        {
            var tip = parent.Frame.Project(Flat(vertices[quad * 4 + 2]));
            var tail = parent.Frame.Project(Flat(vertices[quad * 4 + 3]));
            if (tip.Distance > parent.Length - 1)
                continue;
            Assert.True(tip.Distance > tail.Distance + Guidance.Length / 2, "the tip lies ahead of the tail");
        }
    }

    [Fact]
    public void Every_arm_knows_how_far_its_corners_are_from_its_outline()
    {
        var network = Network(ForkSide.Far);
        var fork = network.OpenFork!;
        var chevrons = LaneGuide.Chevrons(network, fork, Guidance);
        var edges = chevrons.Edges;

        // Every arm is a quad, its corners in order: tail's back, tip's back, tip, tail.
        for (var quad = 0; quad < edges.Length / 4; quad++)
        {
            var (tailBack, tipBack, tip, tail) = (edges[quad * 4], edges[quad * 4 + 1], edges[quad * 4 + 2], edges[quad * 4 + 3]);

            // Each corner lies on the two edges it joins.
            Assert.Equal(0, tailBack.Tail);
            Assert.Equal(0, tailBack.Back);
            Assert.Equal(0, tipBack.Back);
            Assert.Equal(0, tip.Front);
            Assert.Equal(0, tail.Tail);
            Assert.Equal(0, tail.Front);

            // Across the arm, from its front to its back, it is thinner than its stroke, which runs along the road.
            Assert.InRange(tailBack.Front, 0.05f, Guidance.Stroke);
            Assert.Equal(tailBack.Front, tail.Back, 0.01f);
            Assert.Equal(tipBack.Front, tip.Back, 0.01f);

            // The tail end runs along the road, so the tip lies the arm's reach across the lane from it.
            var reach = Guidance.Width * Settings.Layout.LaneWidth / 2;
            Assert.InRange(tip.Tail, reach * 0.9f, reach * 1.1f);
            Assert.InRange(tipBack.Tail, reach * 0.9f, reach * 1.1f);
        }
    }

    [Fact]
    public void Each_correct_lane_has_a_row_evenly_spaced_along_the_road()
    {
        var network = Network(ForkSide.Near);
        var fork = network.OpenFork!;
        var chevrons = LaneGuide.Chevrons(network, fork, Guidance);

        // Two arms of four corners each per chevron, one chevron per lane at every spacing.
        var rows = chevrons.Along.GroupBy(along => along).ToList();
        Assert.All(rows, row => Assert.Equal(2 * 4 * 2, row.Count()));
        var places = rows.Select(row => row.Key).Order().ToList();
        Assert.All(places.Zip(places.Skip(1)), pair => Assert.Equal(Guidance.Spacing, pair.Second - pair.First, 0.01f));
    }

    [Fact]
    public void The_pulse_runs_along_the_rows_towards_the_split()
    {
        // A crest at one chevron reaches the next one further on a little later.
        var step = 0.05;
        var here = LaneGuide.Pulse(0, 0, Guidance);
        var later = LaneGuide.Pulse(step, (float)(Guidance.WaveLength * step / Guidance.Period), Guidance);

        Assert.Equal(here, later, 0.001f);
        Assert.Equal(LaneGuide.Pulse(0.3, 100, Guidance), LaneGuide.Pulse(0.3 + Guidance.Period, 100, Guidance), 0.001f);
        Assert.InRange(Enumerable.Range(0, 100).Max(i => LaneGuide.Pulse(i * Guidance.Period / 100, 7, Guidance)), 0.99f, 1);
        Assert.InRange(Enumerable.Range(0, 100).Min(i => LaneGuide.Pulse(i * Guidance.Period / 100, 7, Guidance)), 0, 0.01f);
    }

    [Fact]
    public void Without_a_wave_length_every_chevron_pulses_together()
    {
        var together = Guidance with { WaveLength = 0 };

        Assert.Equal(LaneGuide.Pulse(0.37, 0, together), LaneGuide.Pulse(0.37, 123, together));
    }

    [Fact]
    public void The_chevrons_stay_until_the_bike_has_left_them_behind_the_camera()
    {
        var camera = new CameraSettings();
        var c = camera.Sanitized();
        var behind = c.EdgeMargin * CameraFraming.VisibleWidth(c.Distance, c.FieldOfView, Guidance.WidestScreen);

        Assert.False(LaneGuide.OutOfSight(1000, 1000 + 1, camera, Guidance));
        Assert.False(LaneGuide.OutOfSight(1000, 1000 + behind, camera, Guidance));
        Assert.True(LaneGuide.OutOfSight(1000, 1000 + behind + Guidance.Length + 20, camera, Guidance));
    }

    [Fact]
    public void The_chevrons_end_a_little_past_the_correct_branchs_nose()
    {
        var network = Network(ForkSide.Far);
        var fork = network.OpenFork!;
        var branch = network.Sections[fork.Far.Section];

        Assert.Equal(branch.PathStart + fork.Far.Nose + Guidance.Follow, LaneGuide.End(network, fork, Guidance), 0.01f);
        Assert.Equal(fork.Path - Guidance.Lead, LaneGuide.Start(fork, Guidance));
    }
}
