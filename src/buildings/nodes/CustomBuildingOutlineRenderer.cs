#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using InteractiveFiction.Buildings.Dto;
using InteractiveFiction.Buildings.Rendering;

namespace InteractiveFiction.Buildings.Nodes;

/// <summary>One isolated capture world per map viewport. Only published custom meshes enter this world.</summary>
[Tool]
[GlobalClass]
public partial class CustomBuildingOutlineRenderer : Node3D
{
    private readonly Dictionary<ulong, long> _revisions = [];
    private readonly Dictionary<ulong, MeshInstance3D> _proxies = [];
    private readonly Dictionary<ulong, CustomBuildingRenderDto> _snapshots = [];
    private BuildingOutlineEffect? _effect;
    private MeshInstance3D? _overlay;
    private ShaderMaterial? _lineMaterial;
    private SubViewport? _capture;
    private Camera3D? _camera;
    public int CaptureCount => _proxies.Count;
    public Vector2I CaptureSize => _capture?.Size ?? default;

    [ExportCategory("Line detection")]
    [Export(PropertyHint.Range, "0.001,0.1,0.001")] public float DepthSensitivity { get; set; } = 0.01f;
    [Export(PropertyHint.Range, "1,180,1")] public float NormalAngleDegrees { get; set; } = 30;

    public override string[] _GetConfigurationWarnings() =>
        RenderingServer.GetCurrentRenderingMethod() == "forward_plus" ? [] :
        ["Custom building cel outlines require Forward+. Transparent fill remains available."];

    public override void _EnterTree()
    {
        ProcessPriority = 100;
        _capture = new SubViewport
        {
            Name = "CustomBuildingCapture", OwnWorld3D = true, Size = new Vector2I(2, 2),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
            TransparentBg = true,
        };
        AddChild(_capture, false, InternalMode.Back);
        _camera = new Camera3D { Current = true, Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black,
            AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
        }};
        _capture.AddChild(_camera);
        if (RenderingServer.GetRenderingDevice() is not null && RenderingServer.GetCurrentRenderingMethod() == "forward_plus")
        {
            _effect = new BuildingOutlineEffect();
            _camera.Compositor = new Compositor { CompositorEffects = [_effect] };
            var material = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://src/buildings/nodes/hologram_lines.gdshader"), RenderPriority = -1,
            };
            _lineMaterial = material;
            material.SetShaderParameter("line_texture", _effect.Lines);
            material.SetShaderParameter("surface_depth", _effect.SurfaceDepth);
            material.SetShaderParameter("capture_dependency", _capture.GetTexture());
            _overlay = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(2, 2), Material = material },
                ExtraCullMargin = 16384, IgnoreOcclusionCulling = true, Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_overlay, false, InternalMode.Back);
        }
    }

    public void OnRenderChanged(CustomBuildingRenderDto snapshot)
    {
        if (_revisions.TryGetValue(snapshot.InstanceId, out var revision) && revision >= snapshot.Revision) return;
        _revisions[snapshot.InstanceId] = snapshot.Revision;
        if (snapshot.Removed || snapshot.Mesh is null)
        {
            if (_proxies.Remove(snapshot.InstanceId, out var old)) { old.GetParent().RemoveChild(old); old.QueueFree(); }
            _snapshots.Remove(snapshot.InstanceId);
        }
        else if (_capture is not null)
        {
            if (!_proxies.TryGetValue(snapshot.InstanceId, out var proxy))
            {
                proxy = new MeshInstance3D
                {
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                    MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/buildings/nodes/hologram_capture.gdshader") },
                };
                _proxies[snapshot.InstanceId] = proxy;
                _capture.AddChild(proxy);
            }
            proxy.Mesh = snapshot.Mesh;
            proxy.Transform = snapshot.Placement;
            _snapshots[snapshot.InstanceId] = snapshot;
        }
        UpdateStyles();
    }

    private void UpdateStyles()
    {
        var values = new float[(_snapshots.Count + 1) * 8];
        var id = 0;
        foreach (var (instance, snapshot) in _snapshots)
        {
            id++;
            ((ShaderMaterial)_proxies[instance].MaterialOverride).SetShaderParameter("identity_code",
                new Vector3((id & 255) / 255f, ((id >> 8) & 255) / 255f, ((id >> 16) & 255) / 255f));
            var color = snapshot.Color.SrgbToLinear();
            var offset = id * 8;
            values[offset] = color.R; values[offset + 1] = color.G; values[offset + 2] = color.B;
            values[offset + 3] = snapshot.Color.A;
            values[offset + 4] = snapshot.Width; values[offset + 5] = snapshot.Energy;
        }
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        _effect?.Configure(bytes, DepthSensitivity, NormalAngleDegrees);
        _styleBytes = bytes;
    }
    private byte[] _styleBytes = new byte[32];

    public override void _Process(double delta)
    {
        if (_capture is null || _camera is null) return;
        Viewport viewport = GetViewport();
#if TOOLS
        // Edited scene nodes live outside the 3D editor pane; their own viewport has no editor camera.
        if (Engine.IsEditorHint()) viewport = EditorInterface.Singleton.GetEditorViewport3D(0);
#endif
        // canvas_items scaling keeps the visible rect in logical units; outlines need rendered pixels.
        var size = viewport switch
        {
            Window window => window.Size,
            SubViewport sub => sub.Size,
            _ => (Vector2I)viewport.GetVisibleRect().Size,
        };
        var active = viewport.GetCamera3D();
        var enabled = size.X > 0 && size.Y > 0 && active is not null && _effect is not null && _proxies.Count > 0 &&
            RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
        _capture.RenderTargetUpdateMode = enabled ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (_overlay is not null) _overlay.Visible = false;
        if (!enabled) return;
        _effect!.Configure(_styleBytes, DepthSensitivity, NormalAngleDegrees);
        _overlay!.GlobalPosition = active!.GlobalPosition;
        _capture.Size = size;
        // Resizing replaces the textures. Let bindings settle before drawing the new size.
        _overlay.Visible = _effect.IsReadyFor(_capture.Size);
        _camera.GlobalTransform = active!.GetCameraTransform();
        _lineMaterial!.SetShaderParameter("capture_camera_position", _camera.GlobalTransform.Origin);
        _lineMaterial.SetShaderParameter("capture_camera_backward", _camera.GlobalTransform.Basis.Z.Normalized());
        _camera.Projection = active.Projection;
        _camera.KeepAspect = active.KeepAspect;
        _camera.Fov = active.Fov;
        _camera.Size = active.Size;
        _camera.FrustumOffset = active.FrustumOffset;
        _camera.Near = active.Near;
        _camera.Far = active.Far;
    }

    public override void _ExitTree()
    {
        _effect?.Release();
        _effect = null;
        _overlay?.QueueFree();
        _overlay = null;
        _lineMaterial = null;
        _snapshots.Clear();
        _proxies.Clear();
        _revisions.Clear();
        _capture?.QueueFree();
        _capture = null;
        _camera = null;
    }
}
