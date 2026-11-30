using System.Numerics;
using BlipsAndBlops.Geometry;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How high a tower between the highway and the camera may stand without hiding any of the highway.
/// <para>
/// The driving camera never turns: it only looks down, straight across the road (<see cref="CameraFraming"/>). So how
/// high a point shows on screen depends on its height and depth (Y and Z), never on X. A point under the plane through
/// the camera and the bottom of the highway's near side, which runs along X, shows below that edge on screen. A roof
/// under that plane can pass along the bottom of the screen but never covers the road, its walls or its deck.
/// </para>
/// <para>
/// Where the camera is while a tower is on screen depends on where the bike is, which way it rides, how wide the screen
/// is, and how far the camera lags behind the road's bends as it follows them (<see cref="CameraFraming.Follow"/>). The
/// ceiling holds for all of it: every place along X the camera can hang while the tower is on screen, the camera's
/// depth anywhere between following the road exactly and lagging behind it at the bike's top speed, either way of
/// travel, and screens from square to <c>maxAspect</c> wide. For each, it takes the near edge at the tower's own column
/// on screen.
/// </para>
/// </summary>
public sealed class SightClearance
{
    private const float GridStep = 1f;
    private const int Rounds = 8;
    private static readonly float[] Aspects = [1f, 4f / 3, 16f / 10, 16f / 9, 2f];

    private readonly float[] _edgeX;
    private readonly float[] _edgeZ;
    private readonly float _gridStart;
    private readonly float[] _cameraZMin;
    private readonly float[] _cameraZMax;
    private readonly float _height;
    private readonly float _back;
    private readonly float _distance;
    private readonly float _edgeHeight;
    private readonly float _margin;
    private readonly float _halfWidth;

    /// <param name="spine">The highway's centre line.</param>
    /// <param name="layout">The highway's cross-section, for where its near side is and how deep its deck hangs.</param>
    /// <param name="camera">Where the camera hangs and how it follows the road.</param>
    /// <param name="maxSpeed">The bike's top speed, for how far the camera can lag behind the road.</param>
    /// <param name="maxAspect">The widest screen, width over height, to keep the highway in view for.</param>
    /// <param name="margin">How far below the line of sight a roof stays.</param>
    public SightClearance(
        HighwaySpine spine, HighwayLayout layout, CameraSettings camera, float maxSpeed, float maxAspect, float margin)
    {
        var l = layout.Sanitized();
        var c = camera.Sanitized();
        _height = c.Height;
        _back = c.Back;
        _distance = c.Distance;
        _edgeHeight = -l.DeckDepth;
        _margin = MathF.Max(margin, 0);
        var widest = MathF.Max(maxAspect, Aspects[^1]);
        _halfWidth = MathF.Tan(c.FieldOfView * MathF.PI / 360) * widest;

        var outer = l.HalfWidth + l.WallThickness;
        var edge = spine.Distances.Select(distance => spine.PointAt(distance, -outer)).ToArray();
        _edgeX = edge.Select(point => point.X).ToArray();
        _edgeZ = edge.Select(point => point.Y).ToArray();

        var spineX = spine.Points.Select(point => point.X).ToArray();
        var distances = spine.Distances.ToArray();
        var lead = CameraFraming.VisibleWidth(c.Distance, c.FieldOfView, widest);
        _gridStart = MathF.Floor(spineX.Min() - lead);
        var count = (int)MathF.Ceiling((spineX.Max() + lead - _gridStart) / GridStep) + 1;
        _cameraZMin = Enumerable.Repeat(float.NaN, count).ToArray();
        _cameraZMax = Enumerable.Repeat(float.NaN, count).ToArray();

        foreach (var direction in new[] { TravelDirection.Right, TravelDirection.Left })
        foreach (var aspect in Aspects.Append(widest).Distinct())
            Follow(spine, spineX, distances, c, direction, aspect, maxSpeed);
    }

    /// <summary>
    /// The height of the plane of sight above <paramref name="z"/>: the plane through the camera, at
    /// <paramref name="cameraHeight"/> and <paramref name="cameraZ"/>, and the edge to keep in view, at
    /// <paramref name="edgeHeight"/> and <paramref name="edgeZ"/>.
    /// </summary>
    public static float PlaneHeight(float z, float edgeZ, float edgeHeight, float cameraZ, float cameraHeight) =>
        edgeHeight + (cameraHeight - edgeHeight) * (z - edgeZ) / MathF.Max(cameraZ - edgeZ, 0.5f);

    /// <summary>
    /// The highest a near tower standing on <paramref name="footprint"/> may reach, as a height in the world (the road
    /// is at 0), without hiding the highway from the camera wherever it is while the tower is on screen.
    /// </summary>
    /// <remarks>
    /// Where a roof is on screen, and so which camera places see it, depends on its height: the lower, the further
    /// from the camera and the longer it is on screen. So the ceiling is found in rounds: the plane of sight from every
    /// place that sees a roof at the last round's height, until lowering it brings no new place into view.
    /// </remarks>
    public float Ceiling(OrientedRectangle footprint)
    {
        var height = 0f;
        var ceiling = float.PositiveInfinity;
        for (var round = 0; round < Rounds; round++)
        {
            ceiling = float.PositiveInfinity;
            foreach (var corner in footprint.Corners)
                ceiling = MathF.Min(ceiling, Ceiling(corner, height));
            if (ceiling >= height - 0.05f)
                break;
            height = ceiling;
        }

        return ceiling - _margin;
    }

    /// <summary>The highest a roof corner seen at <paramref name="height"/> may be, from every camera place that sees it.</summary>
    private float Ceiling(Vector2 corner, float height)
    {
        var ceiling = float.PositiveInfinity;
        var reach = Depth(height, corner.Y, CameraZ(corner.X, max: true)) * _halfWidth + GridStep;
        for (var x = corner.X - reach; x <= corner.X + reach; x += GridStep)
        {
            var cell = Cell(x);
            if (cell < 0 || float.IsNaN(_cameraZMin[cell]))
                continue;
            foreach (var cameraZ in new[] { _cameraZMin[cell], _cameraZMax[cell] })
                ceiling = MathF.Min(ceiling, Ceiling(corner, height, x, cameraZ));
        }

        return ceiling;
    }

    /// <summary>
    /// The highest a roof corner at <paramref name="height"/> may be from the camera at <paramref name="cameraX"/> and
    /// <paramref name="cameraZ"/>: under the plane to the near edge where it runs behind the corner on screen. Off
    /// screen, or behind the camera, it may be anything.
    /// </summary>
    private float Ceiling(Vector2 corner, float height, float cameraX, float cameraZ)
    {
        var depth = Depth(height, corner.Y, cameraZ);
        if (depth <= 1e-3f)
            return float.PositiveInfinity;
        var across = (corner.X - cameraX) / depth;
        if (MathF.Abs(across) > _halfWidth)
            return float.PositiveInfinity;

        // The edge point in the same column: as far across, for its own depth, as the corner is for its.
        var edgeX = corner.X;
        float? edgeZ = null;
        for (var step = 0; step < 3; step++)
        {
            edgeZ = EdgeZ(edgeX);
            if (edgeZ is not { } z)
                return float.PositiveInfinity;
            edgeX = cameraX + across * Depth(_edgeHeight, z, cameraZ);
        }

        return edgeZ is { } edge ? PlaneHeight(corner.Y, edge, _edgeHeight, cameraZ, _height) : float.PositiveInfinity;
    }

    /// <summary>How far in front of the camera, along its view, a point at <paramref name="height"/> and <paramref name="z"/> is.</summary>
    private float Depth(float height, float z, float cameraZ) =>
        (_height * (_height - height) + _back * (cameraZ - z)) / _distance;

    /// <summary>Where along Z the highway's near edge runs at <paramref name="x"/>; null past its ends.</summary>
    private float? EdgeZ(float x)
    {
        if (x < _edgeX[0] || x > _edgeX[^1])
            return null;
        var index = Array.BinarySearch(_edgeX, x);
        if (index >= 0)
            return _edgeZ[index];
        index = ~index;
        var t = (x - _edgeX[index - 1]) / MathF.Max(_edgeX[index] - _edgeX[index - 1], 1e-6f);
        return float.Lerp(_edgeZ[index - 1], _edgeZ[index], t);
    }

    private float CameraZ(float x, bool max)
    {
        var cell = Math.Clamp(Cell(x), 0, _cameraZMin.Length - 1);
        var z = max ? _cameraZMax[cell] : _cameraZMin[cell];
        return float.IsNaN(z) ? _cameraZMax.Where(value => !float.IsNaN(value)).DefaultIfEmpty(_back).Max() : z;
    }

    private int Cell(float x)
    {
        var cell = (int)MathF.Round((x - _gridStart) / GridStep);
        return cell >= 0 && cell < _cameraZMin.Length ? cell : -1;
    }

    /// <summary>
    /// Rides the whole highway one way, on one screen, and widens every place's range of camera depths by where the
    /// camera wants to be there and where it is lagging behind at the bike's top speed.
    /// </summary>
    private void Follow(
        HighwaySpine spine, float[] spineX, float[] distances, CameraSettings c, TravelDirection direction, float aspect, float maxSpeed)
    {
        var lead = CameraFraming.Lead(c, aspect, direction);
        var cells = Enumerable.Range(0, _cameraZMin.Length);
        if (direction == TravelDirection.Left)
            cells = cells.Reverse();

        // Time per step at top speed: the longer the camera has, the closer it keeps up, so top speed lags the most.
        var blend = maxSpeed > 1e-3f ? 1 - MathF.Exp(-c.Smoothing * GridStep / maxSpeed) : 1;
        float? lagging = null;
        foreach (var cell in cells)
        {
            var cameraX = _gridStart + cell * GridStep;
            var bikeX = cameraX - lead;
            if (bikeX < spineX[0] || bikeX > spineX[^1])
                continue;

            var target = CameraFraming.RoadTarget(spine, DistanceAt(spineX, distances, bikeX), lead, direction);
            lagging = lagging is { } z ? z + (target - z) * blend : target;
            Widen(cell, target + _back);
            Widen(cell, lagging.Value + _back);
        }
    }

    private void Widen(int cell, float cameraZ)
    {
        _cameraZMin[cell] = float.IsNaN(_cameraZMin[cell]) ? cameraZ : MathF.Min(_cameraZMin[cell], cameraZ);
        _cameraZMax[cell] = float.IsNaN(_cameraZMax[cell]) ? cameraZ : MathF.Max(_cameraZMax[cell], cameraZ);
    }

    private static float DistanceAt(float[] spineX, float[] distances, float x)
    {
        var index = Array.BinarySearch(spineX, x);
        if (index >= 0)
            return distances[index];
        index = Math.Clamp(~index, 1, spineX.Length - 1);
        var t = (x - spineX[index - 1]) / MathF.Max(spineX[index] - spineX[index - 1], 1e-6f);
        return float.Lerp(distances[index - 1], distances[index], Math.Clamp(t, 0, 1));
    }
}
