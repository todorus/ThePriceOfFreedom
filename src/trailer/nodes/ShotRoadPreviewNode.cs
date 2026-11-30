#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Driving.Nodes;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// Draws the shot's road in the editor, where the game's highway does not run, from the same geometry the highway
/// builds (<see cref="PieceGeometry"/>): its surface, lines, walls, deck and trim, as its own mesh. It never draws in the
/// running scene, where the game's highway takes over, and the mesh it draws is never saved with the scene.
/// </summary>
/// <remarks>Keep it at the scene's origin: the road is built in world space.</remarks>
[Tool]
[GlobalClass]
public partial class ShotRoadPreviewNode : MeshInstance3D
{
    /// <summary>The colour of the road surface; the driving scene's highway is set to this.</summary>
    [ExportCategory("Look")]
    [Export] public Color RoadColor { get; set; } = new(0.115f, 0.167f, 0.263f);

    /// <summary>The colour of the walls.</summary>
    [Export] public Color WallColor { get; set; } = new(0.5f, 0.52f, 0.58f);

    /// <summary>The colour of the painted lines.</summary>
    [Export] public Color LineColor { get; set; } = new(0.9f, 0.88f, 0.8f);

    /// <summary>The colour of the deck below the road.</summary>
    [Export] public Color DeckColor { get; set; } = new(0.32f, 0.33f, 0.38f);

    /// <summary>The colour of the trim along the bottom of the deck's sides.</summary>
    [Export] public Color TrimColor { get; set; } = new(0.2f, 0.85f, 1f);

    public override void _Ready()
    {
        // The game's highway draws the road in the running scene.
        if (!Engine.IsEditorHint())
            Mesh = null;
    }

    /// <summary>The road to draw, in the editor. Connect the shot root's <c>Previewed</c> here.</summary>
    public void OnPreviewed(DriveDto dto)
    {
        if (!Engine.IsEditorHint() || dto.Value is not { } drive)
        {
            Mesh = null;
            return;
        }

        var road = Material(RoadColor);
        var wall = Material(WallColor);
        var line = Material(LineColor);
        var deck = Material(DeckColor);
        var trim = Material(TrimColor);
        var mesh = new ArrayMesh();
        // Every piece in one go, five surfaces a piece: a shot's road is a single piece, well within a mesh's surfaces.
        foreach (var piece in drive.Network.Pieces)
        {
            var chunk = PieceGeometry.Build(piece, drive.Layout, piece.From, piece.To);
            mesh.AddSurface(chunk.Road, road);
            mesh.AddSurface(chunk.Walls, wall);
            mesh.AddSurface(chunk.Lines, line);
            mesh.AddSurface(chunk.Deck, deck);
            mesh.AddSurface(chunk.Trim, trim);
        }

        Mesh = mesh;
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        // The mesh is drawn from the shot every time it is staged: never store it in the scene.
        if (property["name"].AsStringName() == MeshInstance3D.PropertyName.Mesh)
            property["usage"] = (int)(property["usage"].As<PropertyUsageFlags>() & ~PropertyUsageFlags.Storage);
    }

    private static StandardMaterial3D Material(Color color) => new() { AlbedoColor = color, Roughness = 0.6f };
}
