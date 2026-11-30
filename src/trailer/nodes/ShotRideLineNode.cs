#nullable enable

using Godot;
using InteractiveFiction.Trailer.Dto;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// Draws the bike's ride up to the hero point as a line along the road, in the editor, where the light trail does not
/// run. It never draws in the running scene, and the line it draws is never saved with the scene.
/// </summary>
/// <remarks>Keep it at the scene's origin: the ride is in world space.</remarks>
[Tool]
[GlobalClass]
public partial class ShotRideLineNode : MeshInstance3D
{
    /// <summary>How many points of the ride the line is drawn through, at most.</summary>
    private const int MaxPoints = 400;

    /// <summary>The colour of the line.</summary>
    [ExportCategory("Look")]
    [Export] public Color LineColor { get; set; } = new(1f, 0.15f, 0.25f);

    /// <summary>How high above the road the line is drawn, so the road does not hide it.</summary>
    [Export(PropertyHint.Range, "0,2,0.01,suffix:m")]
    public float Height { get; set; } = 0.05f;

    public override void _Ready()
    {
        // The light trail shows the ride in the running scene.
        if (!Engine.IsEditorHint())
            Mesh = null;
    }

    /// <summary>The ride to draw, in the editor. Connect the shot root's <c>Staged</c> here.</summary>
    public void OnStaged(ShotStageDto stage)
    {
        var ride = stage.Ride;
        if (!Engine.IsEditorHint() || ride.Count < 2)
        {
            Mesh = null;
            return;
        }

        var line = new ImmediateMesh();
        line.SurfaceBegin(Mesh.PrimitiveType.LineStrip, new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = LineColor,
            NoDepthTest = true,
        });
        var every = System.Math.Max(ride.Count / MaxPoints, 1);
        for (var i = 0; i < ride.Count; i += every)
            line.SurfaceAddVertex(new Vector3(ride[i].Position.X, Height, ride[i].Position.Y));
        line.SurfaceAddVertex(new Vector3(ride[^1].Position.X, Height, ride[^1].Position.Y));
        line.SurfaceEnd();
        Mesh = line;
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        // The line is drawn from the shot every time it is staged: never store it in the scene.
        if (property["name"].AsStringName() == MeshInstance3D.PropertyName.Mesh)
            property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Storage);
    }
}
