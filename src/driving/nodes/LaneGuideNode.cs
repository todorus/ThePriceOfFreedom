#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using BlipsAndBlops.EventBus.Model;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Shows the way at every split: a row of chevrons on each lane of the correct branch, pointing the way to go, from
/// <see cref="Lead"/> before the split, round with the correct branch where the branches part, and a little way into it
/// (<see cref="LaneGuide"/>). A pulse runs through the chevrons' fill along the rows towards the split, from
/// <see cref="LowColor"/> to <see cref="HighColor"/> and back, while their outline stays <see cref="OutlineColor"/>.
/// The chevrons stay, whichever fork the bike takes, until the bike has left them behind the camera.
/// </summary>
/// <remarks>
/// Keep it at the scene's origin: the chevrons are built in world space and drawn by <c>lane_guide.gdshader</c>.
/// Connect the driving root's <c>Prepared</c> to <see cref="OnPrepared"/> and its <c>RouteChanged</c> to
/// <see cref="OnRouteChanged"/>, and the bike's <c>Moved</c> to <see cref="OnBikeMoved"/>; every connection may be
/// deferred. The chevrons are presentation only.
/// </remarks>
[GlobalClass]
public partial class LaneGuideNode : Node3D, IDomainEventPublisher
{
    /// <summary>Publishes how long taking in a changed road took (<c>RouteChangeAppliedEvent</c>), as telemetry.</summary>
    public event Action<DomainEventDto>? EmitDomainEvent;

    private const string DefaultShader = "res://src/driving/nodes/lane_guide.gdshader";

    private readonly Dictionary<int, Guide> _guides = [];
    private ShaderMaterial? _material;
    private Drive? _drive;
    private float _path;

    /// <summary>The colour, and with its alpha how opaque, the chevrons' fill is at the low of the pulse.</summary>
    [ExportCategory("Look")]
    [Export] public Color LowColor { get; set; } = new(0.1f, 0.6f, 0.35f, 0.15f);

    /// <summary>The colour, and with its alpha how opaque, the chevrons' fill is at the high of the pulse.</summary>
    [Export] public Color HighColor { get; set; } = new(0.3f, 1f, 0.6f, 0.9f);

    /// <summary>The colour, and with its alpha how opaque, the chevrons' outline is; it does not pulse.</summary>
    [Export] public Color OutlineColor { get; set; } = new(0.3f, 1f, 0.6f, 0.9f);

    /// <summary>How wide the chevrons' outline is, on the road; 0 draws none.</summary>
    [Export(PropertyHint.Range, "0,1,0.01,or_greater,suffix:m")] public float OutlineWidth { get; set; } = 0.15f;

    /// <summary>How brightly the colours shine; above 1 the scene's glow blooms them.</summary>
    [Export(PropertyHint.Range, "0,16,0.1")] public float Energy { get; set; } = 1.5f;

    /// <summary>The shader the chevrons are drawn with; <c>lane_guide.gdshader</c> when none is assigned.</summary>
    [Export] public Shader? Shader { get; set; }

    /// <summary>How far apart two chevrons in a lane are.</summary>
    [ExportCategory("Chevrons")]
    [Export(PropertyHint.Range, "1,100,0.5,or_greater,suffix:m")] public float Spacing { get; set; } = 12f;

    /// <summary>How long a chevron is, from its tails to its tip.</summary>
    [Export(PropertyHint.Range, "0.1,20,0.1,suffix:m")] public float ChevronLength { get; set; } = 3f;

    /// <summary>How wide a chevron is, across the road, as a share of the lane.</summary>
    [Export(PropertyHint.Range, "0.05,1,0.01")] public float ChevronWidth { get; set; } = 0.6f;

    /// <summary>How thick a chevron's arms are, along the road.</summary>
    [Export(PropertyHint.Range, "0.05,5,0.05,suffix:m")] public float Stroke { get; set; } = 0.9f;

    /// <summary>How far before a split its chevrons start.</summary>
    [ExportCategory("Timing")]
    [Export(PropertyHint.Range, "10,2000,10,or_greater,suffix:m")] public float Lead { get; set; } = 400f;

    /// <summary>How far past where the branches' walls meet the chevrons run on into the correct branch.</summary>
    [Export(PropertyHint.Range, "0,200,1,or_greater,suffix:m")] public float Follow { get; set; } = 40f;

    /// <summary>How long one pulse takes to pass a chevron.</summary>
    [Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")] public float Period { get; set; } = 0.8f;

    /// <summary>How far apart two crests of the pulse are as it runs towards the split; 0 pulses every chevron together.</summary>
    [Export(PropertyHint.Range, "0,500,1,or_greater,suffix:m")] public float WaveLength { get; set; } = 48f;

    private GuidanceSettings Settings() => new()
    {
        Lead = Lead,
        Follow = Follow,
        Spacing = Spacing,
        Length = ChevronLength,
        Width = ChevronWidth,
        Stroke = Stroke,
        Period = Period,
        WaveLength = WaveLength,
    };

    /// <summary>The drive to show the way on. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        foreach (var guide in _guides.Values)
            guide.Mesh.QueueFree();
        _guides.Clear();
        _drive = drive;
        _path = drive.Start.Path;
        Add(drive);
    }

    /// <summary>
    /// The drive, changed: a fork taken, and the road built on through the next split. The chevrons of the split
    /// behind stay until they are off camera. Connect the driving root's <c>RouteChanged</c> here; it may be deferred,
    /// and a version older than the one shown is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        var watch = Stopwatch.StartNew();
        Add(drive);
        RouteChangeTiming.Publish(EmitDomainEvent, "LaneGuide", drive.Revision, watch);
    }

    /// <summary>Where the bike is, and how far it has ridden along the road. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance) => _path = distance;

    public override void _Process(double delta)
    {
        if (_drive is not { } drive)
            return;

        var settings = Settings();
        foreach (var (fork, guide) in _guides.ToList())
        {
            if (LaneGuide.OutOfSight(guide.End, _path, drive.Settings.Camera, settings))
            {
                guide.Mesh.QueueFree();
                _guides.Remove(fork);
                continue;
            }

            guide.Mesh.Visible = _path >= guide.Start;
        }
    }

    /// <summary>Lays chevrons at the open split, unless they are there already.</summary>
    private void Add(Drive drive)
    {
        if (drive.Network.OpenFork is not { } fork || _guides.ContainsKey(fork.Id))
            return;

        var settings = Settings();
        var chevrons = LaneGuide.Chevrons(drive.Network, fork, settings);
        var mesh = new ArrayMesh();
        if (!chevrons.Mesh.IsEmpty)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = chevrons.Mesh.Vertices.Select(MeshDataExtensions.ToGodot).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = chevrons.Mesh.Normals.Select(MeshDataExtensions.ToGodot).ToArray();
            // UV.x is the chevron's path distance, for the pulse; UV.y and UV2 how far the vertex is from the outline.
            arrays[(int)Mesh.ArrayType.TexUV] = chevrons.Along.Zip(chevrons.Edges)
                .Select(vertex => new Vector2(vertex.First, vertex.Second.Tail)).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = chevrons.Edges.Select(edges => new Vector2(edges.Front, edges.Back)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = chevrons.Mesh.Indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, Material());
        }

        var instance = new MeshInstance3D
        {
            Name = $"Chevrons{fork.Id}",
            Mesh = mesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(instance);
        _guides[fork.Id] = new Guide(instance, LaneGuide.Start(fork, settings), LaneGuide.End(drive.Network, fork, settings));
    }

    private ShaderMaterial Material()
    {
        _material ??= new ShaderMaterial { Shader = Shader ?? GD.Load<Shader>(DefaultShader) };
        _material.SetShaderParameter("low_color", LowColor);
        _material.SetShaderParameter("high_color", HighColor);
        _material.SetShaderParameter("outline_color", OutlineColor);
        _material.SetShaderParameter("outline_width", Mathf.Max(OutlineWidth, 0));
        _material.SetShaderParameter("energy", Energy);
        _material.SetShaderParameter("period", Mathf.Max(Period, 0.05f));
        _material.SetShaderParameter("wave_length", Mathf.Max(WaveLength, 0));
        return _material;
    }

    /// <summary>The chevrons of one split, and the path distances where they start showing and where they end.</summary>
    private sealed record Guide(MeshInstance3D Mesh, float Start, float End);
}
