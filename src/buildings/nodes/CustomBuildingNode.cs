#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Events;
using Godot;
using InteractiveFiction.Buildings.Dto;

namespace InteractiveFiction.Buildings.Nodes;

/// <summary>Draws any authored static model as a hologram. Generated geometry is never saved into the scene.</summary>
[Tool]
[GlobalClass]
public partial class CustomBuildingNode : Node3D, IDomainEventConsumer
{
	private LocationResource? _location;
	private LocationId? _locationId;
	private ImmutableList<LocationId> _routeDestinations = ImmutableList<LocationId>.Empty;

	[ExportCategory("Location")]
	[Export] public LocationResource? Location
	{
		get => _location;
		set
		{
			_location = value;
			_locationId = value is null ? null : new LocationId(value.Id);
			if (IsInsideTree() && !Engine.IsEditorHint()) UpdateRouteHighlight();
		}
	}

	public void OnDomainEvent(DomainEventDto dto)
	{
		if (dto.Value is not MapRouteDestinationsChangedEvent routes) return;
		_routeDestinations = routes.Destinations;
		UpdateRouteHighlight();
	}

	private void UpdateRouteHighlight()
	{
		if (_locationId is { } id) SetHighlighted(_routeDestinations.Contains(id));
		else if (_highlighted) SetHighlighted(false);
	}

	private Tween? _highlightTween;
	private bool _highlighted;
	[ExportCategory("Highlight")]
	[Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float HighlightInDuration { get; set; } = 0.3f;
	[Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float HighlightOutDuration { get; set; } = 0.5f;

	public void SetHighlightAmount(float amount)
	{
		_highlightTween?.Kill();
		_highlightTween = null;
		ApplyHighlight(amount);
	}

	private void ApplyHighlight(float amount)
	{
		Material?.SetShaderParameter("highlight_amount", float.IsFinite(amount) ? Mathf.Clamp(amount, 0, 1) : 0f);
		PublishRender();
	}

	public void SetHighlighted(bool highlighted)
	{
		if (_highlighted == highlighted) return;
		_highlighted = highlighted;
		_highlightTween?.Kill();
		_highlightTween = null;
		var current = Material?.GetShaderParameter("highlight_amount").AsSingle() ?? 0f;
		var target = highlighted ? 1f : 0f;
		var duration = highlighted ? HighlightInDuration : HighlightOutDuration;
		if (!IsInsideTree() || duration <= 0) { ApplyHighlight(target); return; }
		_highlightTween = CreateTween();
		_highlightTween.TweenMethod(Callable.From<float>(ApplyHighlight), current, target, duration * Mathf.Abs(target - current));
	}

	private PackedScene? _model;
	private ShaderMaterial? _material;
	private Mesh? _mesh;
	private long _renderRevision;
	private CustomBuildingRenderDto? _lastRender;
	private MeshInstance3D? _visual;
	private bool _rebuildPending;
	private Aabb? _bounds;
	private long _revision;

	/// <summary>Connect to BuildingsNode.OnCustomBuildingChanged, synchronously or deferred.</summary>
	[Signal] public delegate void FootprintChangedEventHandler(CustomBuildingFootprintDto footprint);

	[Signal] public delegate void RenderChangedEventHandler(CustomBuildingRenderDto snapshot);

	[ExportCategory("Model")]
	[Export]
	public PackedScene? Model
	{
		get => _model;
		set
		{
			if (ReferenceEquals(_model, value)) return;
			UnsubscribeModel();
			_model = value;
			if (IsInsideTree()) SubscribeModel();
			QueueRebuild();
		}
	}

	// The model it listens to. Only a node in the tree listens, so setting Model before it enters the tree (as the
	// city map's instances do when they override tower.tscn's model) has nothing to disconnect.
	private PackedScene? _subscribedModel;

	private void SubscribeModel()
	{
		if (ReferenceEquals(_subscribedModel, _model)) return;
		UnsubscribeModel();
		if (_model is null) return;
		_model.Changed += QueueRebuild;
		_subscribedModel = _model;
	}

	private void UnsubscribeModel()
	{
		if (_subscribedModel is null) return;
		_subscribedModel.Changed -= QueueRebuild;
		_subscribedModel = null;
	}

	[ExportCategory("Hologram")]
	[Export]
	public ShaderMaterial? Material
	{
		get => _material;
		set
		{
			_material = IsInsideTree() && !Engine.IsEditorHint() ? value?.Duplicate() as ShaderMaterial : value;
			if (_visual is not null) _visual.MaterialOverride = _material;
			if (IsInsideTree()) { PublishRender(); UpdateConfigurationWarnings(); }
		}
	}

	public override void _EnterTree()
	{
		SetNotifyTransform(true);
		if (!Engine.IsEditorHint()) _material = _material?.Duplicate() as ShaderMaterial;
		SubscribeModel();
		QueueRebuild();
	}

	public override void _ExitTree()
	{
		_highlightTween?.Kill();
		UnsubscribeModel();
		_bounds = null;
		_mesh = null;
		PublishRender(true);
		PublishFootprint();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationTransformChanged && IsInsideTree() && _bounds.HasValue)
		{
			PublishFootprint();
			PublishRender();
		}
	}

	// ShaderMaterial parameter edits do not reliably emit Resource.Changed. Compare value snapshots each frame.
	public override void _Process(double delta) => PublishRender();

	private void PublishRender(bool removed = false)
	{
		if (!IsInsideTree() && !removed) return;
		Variant Parameter(string name, Variant fallback)
		{
			var value = Material?.GetShaderParameter(name) ?? default;
			return value.VariantType == Variant.Type.Nil ? fallback : value;
		}
		var placement = GlobalTransform;
		var isRemoved = removed || _mesh is null || !IsVisibleInTree();
		var color = Parameter("outline_color", new Color(0.3f, 0.95f, 1, 0.6f)).AsColor();
		var highlight = Parameter("highlight_outline_color", new Color(1f, 0.15f, 0.75f, 0.6f)).AsColor();
		var amount = Mathf.Clamp(Parameter("highlight_amount", 0f).AsSingle(), 0, 1);
		color = amount <= 0 ? color : amount >= 1 ? highlight
			: color.SrgbToLinear().Lerp(highlight.SrgbToLinear(), amount).LinearToSrgb();
		var width = Parameter("outline_width", 1.25f).AsSingle();
		var energy = Parameter("outline_energy", 1f).AsSingle();
		if (_lastRender is { } last && ReferenceEquals(last.Mesh, _mesh) && last.Placement == placement &&
			last.Removed == isRemoved && last.Color == color && last.Width == width && last.Energy == energy) return;
		var snapshot = new CustomBuildingRenderDto
		{
			InstanceId = GetInstanceId(), Revision = ++_renderRevision, Mesh = _mesh, Placement = placement,
			Removed = isRemoved, Color = color, Width = width, Energy = energy,
		};
		_lastRender = snapshot;
		EmitSignal(SignalName.RenderChanged, snapshot);
	}

	private void PublishFootprint() => EmitSignal(SignalName.FootprintChanged, new CustomBuildingFootprintDto
	{
		InstanceId = GetInstanceId(), Revision = ++_revision,
		Bounds = _bounds ?? default,
		Placement = _bounds.HasValue ? GlobalTransform : Transform3D.Identity,
		Removed = !_bounds.HasValue,
	});

	public override string[] _GetConfigurationWarnings() =>
		Model is null ? ["Assign a static model PackedScene."]
		: Material is null ? ["Assign a material using hologram_mesh.gdshader."] : [];

	private void QueueRebuild()
	{
		if (!IsInsideTree() || _rebuildPending) return;
		_rebuildPending = true;
		Callable.From(Rebuild).CallDeferred();
	}

	private void Rebuild()
	{
		_rebuildPending = false;
		if (!IsInsideTree()) return;
		if (_visual is not null)
		{
			RemoveChild(_visual);
			_visual.QueueFree();
			_visual = null;
		}
		_bounds = null;
		_mesh = null;
		if (Model is null || !Model.CanInstantiate())
		{
			PublishRender();
			PublishFootprint();
			UpdateConfigurationWarnings();
			return;
		}

		var points = new List<Vector3>();
		var normals = new List<Vector3>();
		// Inspect only the asset we own, without assuming a particular imported hierarchy.
		var source = Model.Instantiate();
		try { Collect(source, Transform3D.Identity, points, normals); }
		finally { source.Free(); }
		if (points.Count == 0)
		{
			GD.PushWarning($"Custom building '{Name}' has no static triangle geometry.");
			_mesh = null;
			PublishRender();
			PublishFootprint();
			return;
		}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		_visual = new MeshInstance3D
		{
			Mesh = mesh, MaterialOverride = Material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			GIMode = GeometryInstance3D.GIModeEnum.Disabled,
		};
		AddChild(_visual, false, InternalMode.Back);
		_mesh = mesh;
		PublishRender();
		_bounds = mesh.GetAabb();
		PublishFootprint();
		UpdateConfigurationWarnings();
	}

	private static void Collect(Node node, Transform3D parent, List<Vector3> vertices, List<Vector3> normals)
	{
		var transform = node is Node3D spatial ? parent * spatial.Transform : parent;
		if (node is MeshInstance3D { Mesh: { } mesh } instance)
		{
			if (instance.Skin is not null || instance.GetBlendShapeCount() > 0)
				GD.PushWarning($"Custom holograms use the static pose of '{node.Name}'; deformation is unsupported.");
			for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
			{
				if (mesh is ArrayMesh arrayMesh && arrayMesh.SurfaceGetPrimitiveType(surface) != Mesh.PrimitiveType.Triangles) continue;
				if (mesh is PointMesh) continue;
				var arrays = mesh.SurfaceGetArrays(surface);
				var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
				var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
				var count = indices.Length > 0 ? indices.Length : points.Length;
				var authoredNormals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
				var normalTransform = transform.Basis.Inverse().Transposed();
				for (var i = 0; i + 2 < count; i += 3)
				{
					int Index(int corner) => indices.Length > 0 ? indices[i + corner] : i + corner;
					var a = transform * points[Index(0)];
					var b = transform * points[Index(1)];
					var c = transform * points[Index(2)];
					// Godot uses clockwise front faces.
					var face = (c - a).Cross(b - a);
					if (face.LengthSquared() < 1e-20f) continue;
					for (var corner = 0; corner < 3; corner++)
					{
						vertices.Add(transform * points[Index(corner)]);
						var normal = authoredNormals.Length == points.Length
							? normalTransform * authoredNormals[Index(corner)] : face;
						normals.Add(normal.Normalized());
					}
				}
			}
		}
		foreach (var child in node.GetChildren()) Collect(child, transform, vertices, normals);
	}

}
