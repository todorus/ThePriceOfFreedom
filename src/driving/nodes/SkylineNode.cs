#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Geometry;
using BlipsAndBlops.Geometry.Dto;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Lays out the towers along the highway of the drive it is handed (<see cref="OnPrepared"/>): where they stand and how
/// big they are, by <see cref="Skyline"/>. It does not draw them: it hands them on as blocks with
/// <see cref="BlocksChangedEventHandler"/>, for a <c>BlocksNode</c> to draw in whatever look the scene gives it. Keep it
/// at the scene's origin, with the drawer under it: the towers are laid out in world space.
/// </summary>
/// <remarks>
/// Laying out the towers along a newly built road takes long enough to show as a hitch, so it is never done on the main
/// thread once the drive is under way. While the bike rides towards a split, the towers are laid out off the main thread
/// for both of its outcomes (<see cref="DriveDto.Outcomes"/>); taking the fork then only hands on the towers of the
/// side taken. A changed road that was not worked out ahead is laid out off the main thread too, and its towers handed
/// on once they are: the road it is built on is far ahead of the bike.
/// </remarks>
[GlobalClass]
public partial class SkylineNode : Node3D, IDomainEventPublisher
{
    /// <summary>Publishes how long taking in a changed road took (<c>RouteChangeAppliedEvent</c>), as telemetry.</summary>
    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>The towers as blocks, standing on the ground far below the road. Connect a <c>BlocksNode.OnBlocks</c> here.</summary>
    [Signal] public delegate void BlocksChangedEventHandler(BlocksDto blocks);

    /// <summary>How the skyline is laid out. Read once for every drive.</summary>
    [Export] public SkylineResource? Settings { get; set; }

    private readonly SerialWork _work;
    private Drive? _drive;
    private SkylineSettings _settings = new();
    private ImmutableList<Tower> _towers = [];
    private int _epoch;
    private Ahead? _ahead;

    public SkylineNode() => _work = new SerialWork(this);

    /// <summary>The highway to line with towers. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        _epoch++;
        _drive = drive;
        _settings = (Settings?.ToSkylineSettings() ?? new SkylineSettings()) with { Seed = drive.SeedFor(DriveSeedPart.Skyline) };
        var watch = Stopwatch.StartNew();
        _towers = Skyline.Extend([], drive.Network, drive.Settings, _settings, drive.Start.Section);
        Print(0, watch);
        Hand(_towers);
        WorkAhead(dto.Outcomes);
    }

    /// <summary>
    /// The road, changed: built on past a fork, or dropped far behind the bike. The new road is lined with towers and
    /// the towers along the road dropped go; the others stay. Connect the driving root's <c>RouteChanged</c> here; it
    /// may be deferred, and a version older than the one lined is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        var epoch = _epoch;
        // Not the DTO itself: it is reference counted, and the step may wait on work off the main thread.
        var outcomes = dto.Outcomes;
        _work.Then(async () =>
        {
            var watch = Stopwatch.StartNew();
            var before = _towers;
            var (towers, ms, cached) = await Lined(drive);
            if (epoch != _epoch)
                return;
            _towers = towers;
            RouteChangeTiming.Publish(EmitDomainEvent, "Skyline.Layout.Background", drive.Revision, ms);
            RouteChangeTiming.Publish(EmitDomainEvent, cached ? "Skyline.Layout.Cached" : "Skyline.Layout.Waited", drive.Revision, watch);
            Print(_towers.Count - before.Count, ms);
            watch.Restart();
            Hand(towers);
            RouteChangeTiming.Publish(EmitDomainEvent, "Skyline.Draw", drive.Revision, watch);
            WorkAhead(outcomes);
        });
    }

    /// <summary>
    /// The towers along <paramref name="drive"/>'s road, from those standing now: worked out ahead if they were, for these
    /// very towers; otherwise off the main thread now. How long laying them out took, off the main thread, and whether
    /// they had been worked out ahead.
    /// </summary>
    private async Task<(ImmutableList<Tower> Towers, double Ms, bool Cached)> Lined(Drive drive)
    {
        if (_ahead is { } ahead && ReferenceEquals(ahead.From, _towers))
        {
            try
            {
                foreach (var outcome in await ahead.Work)
                    if (ReferenceEquals(outcome.Drive, drive))
                        return (outcome.Towers, outcome.Ms, true);
            }
            catch (Exception error)
            {
                GD.PushError($"{Name}: laying out the towers ahead failed; laying them out now: {error}");
            }
        }

        var (towers, ms) = await Task.Run(Layout(_towers, drive, _settings));
        return (towers, ms, false);
    }

    /// <summary>
    /// Starts laying out, off the main thread, the towers of both outcomes of the open split, from the towers standing
    /// now.
    /// </summary>
    private void WorkAhead(Task<ForkOutcomes?>? outcomes)
    {
        _ahead = null;
        if (outcomes is null)
            return;
        var from = _towers;
        var settings = _settings;
        _ahead = new Ahead(from, Task.Run(async () =>
        {
            if (await outcomes is not { } both)
                return ImmutableList<Outcome>.Empty;
            return new[] { both.Near.Drive, both.Far.Drive }
                .Select(drive => (Drive: drive, Result: Layout(from, drive, settings)()))
                .Select(laid => new Outcome(laid.Drive, laid.Result.Towers, laid.Result.Ms))
                .ToImmutableList();
        }));
    }

    /// <summary>Lays out the towers along <paramref name="drive"/>'s road, from <paramref name="from"/>: safe off the main thread.</summary>
    private static Func<(ImmutableList<Tower> Towers, double Ms)> Layout(ImmutableList<Tower> from, Drive drive, SkylineSettings settings) =>
        () =>
        {
            var watch = Stopwatch.StartNew();
            var towers = Skyline.Extend(from, drive.Network, drive.Settings, settings, drive.Start.Section);
            return (towers, watch.Elapsed.TotalMilliseconds);
        };

    private void Hand(ImmutableList<Tower> towers)
    {
        var blocks = towers.Select(tower => new Block(tower.Footprint, tower.Bottom, tower.Top)).ToImmutableList();
        EmitSignal(SignalName.BlocksChanged, new BlocksDto { Value = blocks });
    }

    private void Print(int added, Stopwatch watch) => Print(added, watch.Elapsed.TotalMilliseconds);

    private void Print(int added, double ms)
    {
        if (OS.IsDebugBuild())
            GD.Print($"{nameof(SkylineNode)} '{Name}': {_towers.Count} towers ({added:+#;-#;0}) in {ms:F0} ms.");
    }

    public override string[] _GetConfigurationWarnings()
    {
        var warnings = new List<string>();
        if (Settings is null)
            warnings.Add("Assign a SkylineResource to lay the skyline out with; without one it uses the defaults.");
        return warnings.ToArray();
    }

    /// <summary>The towers along one outcome's road, and how long laying them out took.</summary>
    private sealed record Outcome(Drive Drive, ImmutableList<Tower> Towers, double Ms);

    /// <summary>The towers of both outcomes of the open split, being laid out from <paramref name="From"/>.</summary>
    private sealed record Ahead(ImmutableList<Tower> From, Task<ImmutableList<Outcome>> Work);
}
