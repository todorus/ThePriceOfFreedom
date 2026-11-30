#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using BlipsAndBlops.EventBus.Model;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Spans the highway of the drive it is handed (<see cref="OnPrepared"/>) with sign gantries, laid out by
/// <see cref="GantryLayout"/>. It instances <see cref="GantryScene"/> once, as a template, and hands it where every
/// gantry stands: the prefab's parts draw, collide and hang signs for all of them at once. A gantry stands on the spine
/// with its −Z the direction of travel, so its +Z faces the drivers coming at it and +X is their right.
/// </summary>
/// <remarks>Keep it at the scene's origin: the gantries are laid out in world space.</remarks>
[Tool]
[GlobalClass]
public partial class GantriesNode : Node3D, IDomainEventPublisher
{
    /// <summary>Publishes how long taking in a changed road took (<c>RouteChangeAppliedEvent</c>), as telemetry.</summary>
    public event Action<DomainEventDto>? EmitDomainEvent;

    private GantryResource? _settings;
    private PackedScene? _gantryScene;
    private Godot.Collections.Array<PackedScene> _signs = [];
    private GantryFrameNode? _template;

    /// <summary>How often the gantries stand. Read once for every drive.</summary>
    [ExportCategory("Gantries")]
    [Export]
    public GantryResource? Settings
    {
        get => _settings;
        set { _settings = value; if (IsInsideTree()) UpdateConfigurationWarnings(); }
    }

    /// <summary>The gantry prefab, with a <see cref="GantryFrameNode"/> root.</summary>
    [Export]
    public PackedScene? GantryScene
    {
        get => _gantryScene;
        set { _gantryScene = value; if (IsInsideTree()) UpdateConfigurationWarnings(); }
    }

    /// <summary>The signs the gantries' slots pick from, each a scene with a <c>Node3D</c> root.</summary>
    [ExportCategory("Signs")]
    [Export]
    public Godot.Collections.Array<PackedScene> Signs
    {
        get => _signs;
        set { _signs = value ?? []; if (IsInsideTree()) UpdateConfigurationWarnings(); }
    }

    private Drive? _drive;

    /// <summary>The highway to span with gantries. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        _drive = drive;
        Place(drive, false);
    }

    /// <summary>
    /// The road, changed: built on past a fork, or dropped far behind the bike. Every gantry is placed again; those
    /// along the road already built stand where they stood. Connect the driving root's <c>RouteChanged</c> here; it
    /// may be deferred, and a version older than the one spanned is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        Place(drive, true);
    }

    private void Place(Drive drive, bool timed)
    {
        if (Template() is not { } template)
            return;

        var watch = Stopwatch.StartNew();
        var settings = (Settings?.ToGantrySettings() ?? new GantrySettings()) with { Seed = drive.SeedFor(DriveSeedPart.Gantries) };
        var placements = GantryLayout.Place(drive, settings);
        if (timed)
            RouteChangeTiming.Publish(EmitDomainEvent, "Gantries.Layout", drive.Revision, watch);
        watch.Restart();
        var inverse = template.Transform.AffineInverse();
        var frames = placements.Select(placement =>
        {
            var forward = new Vector3(placement.Forward.X, 0, placement.Forward.Y);
            var at = new Transform3D(Basis.LookingAt(forward, Vector3.Up), new Vector3(placement.Position.X, 0, placement.Position.Y));
            return at * inverse;
        });

        template.OnPlaced(new GantryFramesDto
        {
            Frames = frames.ToArray(),
            Seeds = placements.Select(placement => placement.Seed).ToArray(),
            Signs = Signs.ToArray(),
        });
        // With the prefabs' synchronous connections, this is every part of every gantry placed again: the multimeshes,
        // the solids and the signs.
        if (timed)
            RouteChangeTiming.Publish(EmitDomainEvent, "Gantries.Place", drive.Revision, watch);
        if (OS.IsDebugBuild())
            GD.Print($"{nameof(GantriesNode)} '{Name}': {placements.Count} gantries.");
    }

    private GantryFrameNode? Template()
    {
        if (_template is not null)
            return _template;
        if (GantryScene is null || !GantryScene.CanInstantiate())
        {
            GD.PushWarning($"{nameof(GantriesNode)} '{Name}': assign a gantry scene to span the highway with.");
            return null;
        }

        var node = GantryScene.Instantiate();
        if (node is not GantryFrameNode template)
        {
            GD.PushWarning($"{nameof(GantriesNode)} '{Name}': the gantry scene needs a {nameof(GantryFrameNode)} root.");
            node.Free();
            return null;
        }

        template.Name = "Gantry";
        AddChild(template);
        return _template = template;
    }

    public override string[] _GetConfigurationWarnings()
    {
        var warnings = new List<string>();
        if (GantryScene is null)
            warnings.Add("Assign a GantryScene, with a GantryFrameNode root, to span the highway with.");
        if (Settings is null)
            warnings.Add("Assign a GantryResource to lay the gantries out with; without one it uses the defaults.");
        if (Signs.Count == 0)
            warnings.Add("Add sign scenes to Signs; without any the gantries hang none.");
        return warnings.ToArray();
    }
}
