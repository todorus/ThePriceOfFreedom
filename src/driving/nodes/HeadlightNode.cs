#nullable enable

using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// A vehicle's lights: a beam that lights the road ahead, glowing headlight lenses on its front and tail light lenses
/// on its rear. The beam is one spot light, tilted down, however many lamps there are. A beam that casts shadows also
/// projects a picture of its pools of light; Godot places a projector with the light's shadow, so one without lights a
/// plain cone. The lenses glow brighter than the screen shows, so
/// the scene's glow blooms them.
/// </summary>
/// <remarks>
/// Put it at the vehicle's front, at the height of its lamps, facing the way the vehicle goes (−Z). Either set
/// <see cref="Look"/> in the Inspector, or, for a vehicle built in code, hand it a shared look with <see cref="Use"/>
/// before it enters the tree. Without a look it draws nothing.
/// </remarks>
[GlobalClass]
public partial class HeadlightNode : Node3D
{
	private HeadlightLookDto? _look;

	/// <summary>How the headlights look. Empty, there are none.</summary>
	[ExportCategory("Look")]
	[Export]
	public HeadlightResource? Look { get; set; }

	/// <summary>How far behind this node the vehicle's rear is, where the tail lights sit; 0 gives no tail lights.</summary>
	[Export(PropertyHint.Range, "0,20,0.05,or_greater,suffix:m")]
	public float TailDistance { get; set; }

	/// <summary>
	/// The render layers the lenses are drawn on. On the bike, add the <c>Player</c> layer (3) so the motion blur leaves
	/// them sharp.
	/// </summary>
	[Export(PropertyHint.Layers3DRender)]
	public uint LensLayers { get; set; } = 1;

	/// <summary>
	/// Light up with <paramref name="look"/>, shared with other vehicles, rather than <see cref="Look"/>, with the
	/// vehicle's rear <paramref name="tailDistance"/> behind this node. Call it before the node enters the tree.
	/// </summary>
	public void Use(HeadlightLookDto look, float tailDistance)
	{
		_look = look;
		TailDistance = tailDistance;
	}

	public override void _Ready()
	{
		_look ??= Look is { } resource ? HeadlightLookDto.From(resource.ToHeadlightSettings()) : null;
		if (_look is not { } look)
			return;

		var s = look.Settings;
		if (s.BeamEnabled)
		{
			AddChild(new SpotLight3D
			{
				Name = "Beam",
				// Turned about X: negative tilts its front (−Z) down.
				Rotation = new Vector3(-s.Pitch, 0, 0),
				LightColor = new Color(s.BeamColor.X, s.BeamColor.Y, s.BeamColor.Z),
				LightEnergy = s.Energy,
				SpotRange = s.Range,
				SpotAngle = Mathf.RadToDeg(s.Spread),
				LightProjector = look.Projector,
				LightVolumetricFogEnergy = s.FogEnergy,
				ShadowEnabled = s.CastShadows,
			});
		}

		if (look.Lens is null)
			return;

		// Each lens sticks out of the vehicle's body, so the camera, high to the side, sees it.
		var depth = look.LensDepth;
		AddLenses("Headlight", look.Lens, look.FrontLens, -depth / 2, s.LensSpacing);
		if (TailDistance > 0)
			AddLenses("TailLight", look.Lens, look.TailLens, TailDistance + depth / 2, s.LensSpacing);
	}

	private void AddLenses(string name, Mesh mesh, Material? material, float z, float spacing)
	{
		var sides = spacing > 0 ? new[] { -spacing / 2, spacing / 2 } : new[] { 0f };
		for (var i = 0; i < sides.Length; i++)
		{
			AddChild(new MeshInstance3D
			{
				Name = $"{name}{i}",
				Mesh = mesh,
				MaterialOverride = material,
				Position = new Vector3(sides[i], 0, z),
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				Layers = LensLayers,
			});
		}
	}
}
