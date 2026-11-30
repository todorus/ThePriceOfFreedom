#nullable enable

using System.Linq;
using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>Chooses a material override from an authored palette once per spawned mesh.</summary>
[GlobalClass]
public partial class CarMaterialMeshNode : MeshInstance3D
{
	[ExportCategory("Materials")]
	[Export]
	public Godot.Collections.Array<Material> Materials { get; set; } = [];

	public override void _Ready()
	{
		var choices = Materials.Where(material => material is not null).ToArray();
		if (choices.Length > 0)
			MaterialOverride = choices[GD.RandRange(0, choices.Length - 1)];
	}
}
