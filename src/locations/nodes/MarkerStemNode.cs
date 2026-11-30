#nullable enable

using Godot;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// Draws a line from itself to its parent's origin, so something that hovers above a spot shows which spot it
/// belongs to. Move it away from its parent to set how high the marker hovers; the line follows, in the editor too.
/// </summary>
[Tool]
public partial class MarkerStemNode : Node3D
{
    private Color _color = new(0.2f, 1f, 0.35f);
    private ImmediateMesh? _mesh;
    private StandardMaterial3D? _material;
    private MeshInstance3D? _line;
    private float _transparency;

    /// <summary>The line's colour.</summary>
    [Export]
    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            if (_material is not null)
                _material.AlbedoColor = value;
        }
    }

    /// <summary>Recolours the line. Connect a colour signal here.</summary>
    public void ShowColor(Color color) => Color = color;

    /// <summary>Makes the line see-through, from 0 (opaque) to 1 (gone). Connect a transparency signal here.</summary>
    public void ShowTransparency(float transparency)
    {
        _transparency = transparency;
        if (_line is not null)
            _line.Transparency = transparency;
    }

    public override void _EnterTree()
    {
        if (_mesh is null)
        {
            _mesh = new ImmediateMesh();
            _material = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = _color,
            };
            _line = new MeshInstance3D
            {
                Mesh = _mesh,
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transparency = _transparency,
            };
            AddChild(_line, false, InternalMode.Front);
        }
        SetNotifyLocalTransform(true);
        Redraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationLocalTransformChanged)
            Redraw();
    }

    private void Redraw()
    {
        if (_mesh is null)
            return;
        _mesh.ClearSurfaces();
        // The parent's origin, seen from here.
        var origin = Transform.AffineInverse() * Vector3.Zero;
        if (origin.IsZeroApprox())
            return;

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        _mesh.SurfaceAddVertex(Vector3.Zero);
        _mesh.SurfaceAddVertex(origin);
        _mesh.SurfaceEnd();
    }
}
