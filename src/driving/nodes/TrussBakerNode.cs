#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// An editor tool that bakes a lattice truss (<see cref="TrussGeometry"/>) into a mesh file for the gantry prefabs to
/// draw: press <b>Bake</b> in the Inspector. The truss runs along the mesh's X, centred on its origin. Baking over a
/// mesh already saved updates it in place, so every prefab drawing it follows. Nothing is built in the game: the
/// prefabs only load the baked mesh.
/// </summary>
[Tool]
[GlobalClass]
public partial class TrussBakerNode : Node
{
    private static readonly TrussSettings Defaults = new();

    /// <summary>Where the mesh is saved.</summary>
    [ExportCategory("Output")]
    [Export(PropertyHint.SaveFile, "*.tres")] public string OutputPath { get; set; } = "";

    /// <summary>How long the truss is, along X.</summary>
    [ExportCategory("Truss")]
    [Export(PropertyHint.Range, "0.1,100,0.05,or_greater,suffix:m")] public float Length { get; set; } = Defaults.Length;

    /// <summary>How wide its cross-section is, along Z.</summary>
    [Export(PropertyHint.Range, "0.05,10,0.01,suffix:m")] public float Width { get; set; } = Defaults.Width;

    /// <summary>How deep its cross-section is, along Y.</summary>
    [Export(PropertyHint.Range, "0.05,10,0.01,suffix:m")] public float Depth { get; set; } = Defaults.Depth;

    /// <summary>How long one bay is at most; the bays share the length evenly.</summary>
    [Export(PropertyHint.Range, "0.05,10,0.01,suffix:m")] public float BayLength { get; set; } = Defaults.BayLength;

    /// <summary>How thick the chords along the corners are.</summary>
    [Export(PropertyHint.Range, "0.005,1,0.005,suffix:m")] public float ChordThickness { get; set; } = Defaults.ChordThickness;

    /// <summary>How thick the ties and diagonals are; never thicker than the chords.</summary>
    [Export(PropertyHint.Range, "0.005,1,0.005,suffix:m")] public float BraceThickness { get; set; } = Defaults.BraceThickness;

    [ExportToolButton("Bake", Icon = "MeshInstance3D")]
    public Callable BakeButton => Callable.From(() => Bake());

    /// <summary>Builds the truss and saves it at <see cref="OutputPath"/>.</summary>
    public Error Bake()
    {
        if (string.IsNullOrWhiteSpace(OutputPath))
        {
            GD.PushWarning($"{nameof(TrussBakerNode)} '{Name}': set an OutputPath to bake to.");
            return Error.FileBadPath;
        }

        var mesh = ResourceLoader.Exists(OutputPath) && ResourceLoader.Load(OutputPath) is ArrayMesh existing
            ? existing
            : new ArrayMesh();
        mesh.ClearSurfaces();
        mesh.AddSurface(TrussGeometry.Build(new TrussSettings
        {
            Length = Length,
            Width = Width,
            Depth = Depth,
            BayLength = BayLength,
            ChordThickness = ChordThickness,
            BraceThickness = BraceThickness,
        }));

        var error = ResourceSaver.Save(mesh, OutputPath);
        if (error == Error.Ok)
            GD.Print($"{nameof(TrussBakerNode)} '{Name}': baked {OutputPath}.");
        else
            GD.PushError($"{nameof(TrussBakerNode)} '{Name}': could not save {OutputPath}: {error}.");
        return error;
    }
}
