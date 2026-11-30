#nullable enable
using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// TEMPORARY debug helper: draws world-space line segments at runtime through an <see cref="ImmediateMesh"/>,
/// so a controller can visualise vectors (target, velocity, orientation) while a mechanic is being tuned.
/// It owns a child <see cref="MeshInstance3D"/> that renders unshaded, vertex-coloured lines. By default they
/// skip the depth test so they are always visible, on top of the scene geometry; with <c>depthTest</c> they are
/// hidden by whatever geometry lies between them and the camera.
///
/// Usage each frame: <see cref="Begin"/> and <see cref="Line(Vector3, Vector3, Color)"/> for native lines,
/// or <see cref="BeginRibbons"/> and <see cref="Ribbon"/> for thick camera-facing segments, followed by
/// <see cref="Commit"/>. Call <see cref="Clear"/> to erase everything. All coordinates and widths are world-space.
/// </summary>
public sealed class DebugLines3D
{
    private const float DirectionEpsilonSquared = 0.000001f;

    private readonly ImmediateMesh _mesh = new();
    private readonly MeshInstance3D _instance;
    private Camera3D? _ribbonCamera;
    private bool _open;
    private bool _ribbonBatch;

    public DebugLines3D(Node owner, bool depthTest = false)
    {
        _instance = new MeshInstance3D
        {
            Mesh = _mesh,
            // Render in world space regardless of where the owner sits in the tree, and never cast shadows.
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                NoDepthTest = !depthTest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        owner.AddChild(_instance);
    }

    /// <summary>Start a fresh batch of lines for this frame, discarding the previous one.</summary>
    public void Begin()
    {
        _mesh.ClearSurfaces();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        _open = true;
        _ribbonBatch = false;
    }

    /// <summary>Add one world-space segment to the current batch.</summary>
    public void Line(Vector3 from, Vector3 to, Color color)
        => Line(from, to, color, color);

    /// <summary>Add one world-space segment with independently coloured endpoints.</summary>
    public void Line(Vector3 from, Vector3 to, Color fromColor, Color toColor)
    {
        _mesh.SurfaceSetColor(fromColor);
        _mesh.SurfaceAddVertex(from);
        _mesh.SurfaceSetColor(toColor);
        _mesh.SurfaceAddVertex(to);
    }

    /// <summary>
    /// Start a fresh batch of camera-facing ribbons for this frame, discarding the previous batch.
    /// The viewport's active camera determines their orientation.
    /// </summary>
    public bool BeginRibbons()
    {
        _mesh.ClearSurfaces();
        _ribbonCamera = _instance.GetViewport()?.GetCamera3D();
        if (_ribbonCamera is null)
        {
            _open = false;
            return false;
        }

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        _open = true;
        _ribbonBatch = true;
        return true;
    }

    /// <summary>
    /// Add one world-space, camera-facing ribbon with independently coloured endpoints.
    /// Width is the full world-space distance across the ribbon.
    /// </summary>
    public void Ribbon(Vector3 from, Vector3 to, float width, Color fromColor, Color toColor)
    {
        if (!_open || !_ribbonBatch || _ribbonCamera is null || width <= 0)
            return;

        var segment = to - from;
        if (segment.LengthSquared() <= DirectionEpsilonSquared)
            return;

        var direction = segment.Normalized();
        var midpoint = (from + to) * 0.5f;
        var towardCamera = _ribbonCamera.GlobalPosition - midpoint;
        var side = direction.Cross(towardCamera);

        if (side.LengthSquared() <= DirectionEpsilonSquared)
            side = ProjectOntoSegmentPlane(_ribbonCamera.GlobalBasis.X, direction);
        if (side.LengthSquared() <= DirectionEpsilonSquared)
            side = ProjectOntoSegmentPlane(_ribbonCamera.GlobalBasis.Y, direction);
        if (side.LengthSquared() <= DirectionEpsilonSquared)
            side = ProjectOntoSegmentPlane(Vector3.Up, direction);
        if (side.LengthSquared() <= DirectionEpsilonSquared)
            side = ProjectOntoSegmentPlane(Vector3.Right, direction);

        var offset = side.Normalized() * (width * 0.5f);
        AddRibbonVertex(from - offset, fromColor);
        AddRibbonVertex(from + offset, fromColor);
        AddRibbonVertex(to + offset, toColor);
        AddRibbonVertex(from - offset, fromColor);
        AddRibbonVertex(to + offset, toColor);
        AddRibbonVertex(to - offset, toColor);
    }

    /// <summary>Finish and display the current batch.</summary>
    public void Commit()
    {
        if (!_open)
            return;
        _mesh.SurfaceEnd();
        _open = false;
        _ribbonBatch = false;
    }

    /// <summary>Erase all drawn lines.</summary>
    public void Clear()
    {
        _mesh.ClearSurfaces();
        _ribbonCamera = null;
        _open = false;
        _ribbonBatch = false;
    }

    private void AddRibbonVertex(Vector3 position, Color color)
    {
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(position);
    }

    private static Vector3 ProjectOntoSegmentPlane(Vector3 value, Vector3 segmentDirection) =>
        value - segmentDirection * value.Dot(segmentDirection);
}
