using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SkylineTests
{
    private static readonly DrivingSettings Settings = DrivingSettings.Default with
    {
        Spine = new SpineSettings { Seed = 3 },
    };

    // 30 m start inset + 970 m + 500 m run-out: a 1500 m highway.
    private static readonly Drive Drive = Drive.Generate(Settings, TravelDirection.Right, RoutePlan.Straight(970));
    private static readonly SkylineSettings Config = new();
    private static readonly ImmutableList<Tower> Towers = Skyline.Generate(Drive, Config);

    private static float Inner => Drive.Layout.HalfWidth + Drive.Layout.WallThickness;

    [Fact]
    public void The_same_drive_and_seed_give_the_same_skyline()
    {
        Assert.Equal(Towers, Skyline.Generate(Drive, Config));
        Assert.NotEqual(Towers, Skyline.Generate(Drive, Config with { Seed = 2 }));
    }

    [Fact]
    public void It_lines_both_sides_of_the_highway_with_towers_rising_from_far_below()
    {
        Assert.Contains(Towers, tower => tower.Side == HighwaySide.Near);
        Assert.Contains(Towers, tower => tower.Side == HighwaySide.Far);
        Assert.All(Towers, tower => Assert.Equal(-Config.GroundDepth, tower.Bottom));
        Assert.Contains(Towers, tower => tower.Side == HighwaySide.Far && tower.Top > 40);
    }

    [Fact]
    public void Every_tower_keeps_clear_of_the_highway_on_its_own_side()
    {
        foreach (var tower in Towers)
        {
            var sign = tower.Side == HighwaySide.Near ? -1 : 1;
            Assert.True(Drive.Spine.Project(tower.Footprint.Center).Offset * sign > 0, $"{tower} stands on its own side");
            foreach (var corner in tower.Footprint.Corners)
            {
                var point = Drive.Spine.Project(corner);
                if (point.Distance > 1 && point.Distance < Drive.Spine.Length - 1)
                    Assert.True(point.Offset * sign >= Inner + Config.Clearance - 0.5f, $"{tower} keeps clear of the highway");
            }
        }
    }

    [Fact]
    public void Every_tower_is_turned_to_the_road_where_it_stands()
    {
        foreach (var tower in Towers)
        {
            var at = Math.Clamp(Drive.Spine.Project(tower.Footprint.Center).Distance, 0, Drive.Spine.Length);
            var tangent = Drive.Spine.TangentAt(at);
            var along = tower.Footprint.Along;
            Assert.True(MathF.Abs(Vector2.Dot(along, tangent)) > 0.99f, $"{tower} runs along the road");
        }
    }

    [Fact]
    public void Every_tower_keeps_within_its_sizes_and_heights()
    {
        foreach (var tower in Towers)
        {
            var size = tower.Footprint.Size;
            Assert.InRange(MathF.Min(size.X, size.Y), Config.MinSide - 0.01f, Config.MaxSide);
            Assert.InRange(MathF.Max(size.X, size.Y), Config.MinSide, Config.MaxSide + 0.01f);
            Assert.True(tower.Footprint.Aspect <= Config.MaxAspect + 0.01f, $"{tower} keeps within the largest aspect");
            Assert.InRange(tower.Height, 1, Config.MaxHeight + 0.01f);
            if (tower.Side == HighwaySide.Far)
                Assert.True(tower.Height >= Config.MinHeight - 0.01f, $"{tower} is at least the lowest height");
        }
    }

    [Fact]
    public void Even_the_narrow_near_band_holds_a_row_of_towers()
    {
        var blocks = (Drive.Spine.Length + 2 * Config.EndPadding) / (Config.BlockLength + Config.StreetWidth);

        Assert.True(Towers.Count(tower => tower.Side == HighwaySide.Near) >= blocks, "at least one near tower a block on average");
    }

    [Fact]
    public void No_two_towers_overlap()
    {
        var sorted = Towers.OrderBy(tower => tower.Footprint.Center.X).ToArray();
        for (var i = 0; i < sorted.Length; i++)
        {
            for (var j = i + 1; j < sorted.Length; j++)
            {
                var (a, b) = (sorted[i].Footprint, sorted[j].Footprint);
                if (b.Center.X - a.Center.X > 2 * Config.MaxSide)
                    break;
                Assert.False(a.Overlaps(b), $"{a} and {b} overlap");
            }
        }
    }

    [Fact]
    public void Past_either_end_of_the_highway_the_city_goes_on()
    {
        var start = Drive.Spine.PositionAt(0);
        var end = Drive.Spine.PositionAt(Drive.Spine.Length);

        Assert.Contains(Towers, tower => tower.Footprint.Center.X < start.X - 20);
        Assert.Contains(Towers, tower => tower.Footprint.Center.X > end.X + 20);
    }

    [Theory]
    [InlineData(TravelDirection.Right, 98f, 16f / 9)]
    [InlineData(TravelDirection.Left, 98f, 16f / 9)]
    [InlineData(TravelDirection.Right, 98f, 21f / 9)]
    [InlineData(TravelDirection.Left, 98f, 4f / 3)]
    [InlineData(TravelDirection.Right, 15f, 16f / 9)]
    [InlineData(TravelDirection.Left, 15f, 21f / 9)]
    public void Near_roofs_pass_along_the_bottom_of_the_screen_but_never_hide_the_highway(
        TravelDirection direction, float speed, float aspect)
    {
        var drive = Drive.Generate(Settings, direction, RoutePlan.Straight(970));
        var towers = Skyline.Generate(drive, Config)
            .Where(tower => tower.Side == HighwaySide.Near)
            .OrderBy(tower => tower.Footprint.Center.X)
            .ToArray();
        var xs = towers.Select(tower => tower.Footprint.Center.X).ToArray();
        var camera = new CameraFilm(drive, aspect);
        var shown = 0;

        const float dt = 1f / 60;
        var distance = drive.StartDistance;
        for (var step = 0; distance >= 0 && distance <= drive.Spine.Length; step++, distance += direction.Sign() * speed * dt)
        {
            camera.Follow(distance, dt);
            if (step % 3 != 0)
                continue;

            var edge = camera.NearEdge();
            var first = Array.BinarySearch(xs, camera.Focus.X - 120);
            for (var i = first < 0 ? ~first : first; i < towers.Length && xs[i] < camera.Focus.X + 120; i++)
            {
                foreach (var point in Roof(towers[i]))
                {
                    if (camera.Project(point) is not { } screen || MathF.Abs(screen.X) > 1)
                        continue;
                    if (Below(edge, screen.X) is not { } edgeY)
                        continue;
                    if (screen.Y > -1)
                        shown++;
                    Assert.True(screen.Y < edgeY,
                        $"At {distance:0.0} m the roof of {towers[i]} shows at {screen.Y:0.000}, above the highway's near edge at {edgeY:0.000}");
                }
            }
        }

        Assert.True(shown > 0, "some near roofs come into view");
    }

    /// <summary>The roof's corners and the middles of its edges.</summary>
    private static IEnumerable<Vector3> Roof(Tower tower)
    {
        var corners = tower.Footprint.Corners;
        for (var i = 0; i < 4; i++)
        {
            var (a, b) = (corners[i], corners[(i + 1) % 4]);
            yield return new Vector3(a.X, tower.Top, a.Y);
            yield return new Vector3((a.X + b.X) / 2, tower.Top, (a.Y + b.Y) / 2);
        }
    }

    /// <summary>Where on screen, at <paramref name="x"/> across it, the highway's near edge runs; null off its ends.</summary>
    private static float? Below(IReadOnlyList<Vector2> edge, float x)
    {
        for (var i = 1; i < edge.Count; i++)
        {
            var (a, b) = (edge[i - 1], edge[i]);
            if (x < MathF.Min(a.X, b.X) || x > MathF.Max(a.X, b.X) || MathF.Abs(b.X - a.X) < 1e-6f)
                continue;
            return float.Lerp(a.Y, b.Y, (x - a.X) / (b.X - a.X));
        }
        return null;
    }

    /// <summary>The driving camera as <c>DrivingCameraNode</c> places it, with a projection like Godot's.</summary>
    private sealed class CameraFilm(Drive drive, float aspect)
    {
        private readonly CameraSettings _settings = drive.Settings.Camera.Sanitized();
        private float? _roadZ;
        private Matrix4x4 _viewProjection;

        public Vector2 Focus { get; private set; }

        public void Follow(float distance, float dt)
        {
            var lead = CameraFraming.Lead(_settings, aspect, drive.Direction);
            var middle = distance + lead * drive.Direction.Sign();
            var target = (drive.Spine.PositionAt(distance).Y + drive.Spine.PositionAt(middle).Y) / 2;
            _roadZ = _roadZ is { } current ? CameraFraming.Follow(current, target, _settings.Smoothing, dt) : target;

            var bike = drive.Spine.PointAt(distance, drive.Layout.LaneOffset(drive.Settings.Bike.StartLane));
            Focus = CameraFraming.Focus(bike.X, _roadZ.Value, _settings, aspect, drive.Direction);
            var position = CameraFraming.Position(Focus, _settings);
            var view = Matrix4x4.CreateLookAt(position, new Vector3(Focus.X, 0, Focus.Y), Vector3.UnitY);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(_settings.FieldOfView * MathF.PI / 180, aspect, 0.05f, 4000);
            _viewProjection = view * projection;
        }

        /// <summary>Where the point shows on screen, from −1 to 1 either way, up positive; null behind the camera.</summary>
        public Vector2? Project(Vector3 point)
        {
            var clip = Vector4.Transform(new Vector4(point, 1), _viewProjection);
            return clip.W > 1e-4f ? new Vector2(clip.X / clip.W, clip.Y / clip.W) : null;
        }

        /// <summary>The bottom of the deck along the highway's near side, on screen, around the focus.</summary>
        public List<Vector2> NearEdge()
        {
            var outer = drive.Layout.HalfWidth + drive.Layout.WallThickness;
            var around = drive.Spine.Project(Focus).Distance;
            var edge = new List<Vector2>();
            for (var at = MathF.Max(around - 250, 0); at <= MathF.Min(around + 250, drive.Spine.Length); at += 2)
            {
                var point = drive.Spine.PointAt(at, -outer);
                if (Project(new Vector3(point.X, -drive.Layout.DeckDepth, point.Y)) is { } screen)
                    edge.Add(screen);
            }
            return edge;
        }
    }
}
