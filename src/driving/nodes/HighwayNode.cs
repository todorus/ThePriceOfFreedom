#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Builds the road of the drive it is handed (<see cref="OnPrepared"/>), and the road built on as the bike takes forks
/// (<see cref="OnRouteChanged"/>): every piece of it, with its lines, its walls and the deck below it with its glowing
/// trim, a stretch at a time, each stretch its own mesh so the ones off screen are culled. Pieces dropped behind the
/// bike are freed. The walls, including those across the ends, are solid; the road and the deck are not, since nothing
/// on it falls.
/// </summary>
/// <remarks>
/// <para>Keep it at the scene's origin: the highway is built in world space.</para>
/// <para>
/// Building the road on past a fork is a kilometre or more of road at once, so once the drive is under way it never
/// happens in one frame. While the bike rides towards a split, the geometry of the road beyond both of its forks is
/// worked out off the main thread (<see cref="DriveDto.Outcomes"/>). Once the bike takes one, the stretches of the
/// road built on are added <see cref="StretchesPerFrame"/> a frame, in the order the journey drives them; the road it
/// is built on starts at the end of the branch, far ahead of the bike.
/// </para>
/// </remarks>
[GlobalClass]
public partial class HighwayNode : Node3D, IDomainEventPublisher
{
    /// <summary>Publishes how long taking in a changed road took (<c>RouteChangeAppliedEvent</c>), as telemetry.</summary>
    public event Action<DomainEventDto>? EmitDomainEvent;

    private const float ChunkLength = 100f;

    private readonly Dictionary<RoadPiece, List<Node>> _built = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<(RoadPiece Piece, HighwayChunk Chunk)> _pending = new();
    private readonly SerialWork _work;
    private Drive? _drive;
    private int _index;
    private int _epoch;
    private int _queued;
    private Ahead? _ahead;
    private StandardMaterial3D? _road, _wall, _line, _deck, _trim;

    public HighwayNode() => _work = new SerialWork(this);

    /// <summary>How many stretches of road built on past a fork are added each frame, at most.</summary>
    [ExportCategory("Building")]
    [Export(PropertyHint.Range, "1,20,1,or_greater")] public int StretchesPerFrame { get; set; } = 3;

    /// <summary>How many stretches of the road built on past a fork are still to be added.</summary>
    public int PendingStretches => _pending.Count;

    /// <summary>Whether every stretch of the road at <paramref name="revision"/>, or a later one, is built.</summary>
    public bool HasBuilt(int revision) => _pending.Count == 0 && _queued >= revision;

    /// <summary>The colour of the road surface.</summary>
    [ExportCategory("Look")]
    [Export] public Color RoadColor { get; set; } = new(0.13f, 0.13f, 0.16f);

    /// <summary>
    /// How rough the road surface is, from 0 (a mirror) to 1 (matte). Low, the road looks wet: headlights and glowing
    /// lights shine off it.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.01")] public float RoadRoughness { get; set; } = 0.35f;

    /// <summary>The colour of the walls.</summary>
    [Export] public Color WallColor { get; set; } = new(0.5f, 0.52f, 0.58f);

    /// <summary>The colour of the painted lines.</summary>
    [Export] public Color LineColor { get; set; } = new(0.9f, 0.88f, 0.8f);

    /// <summary>The colour of the deck the road is built on, below it.</summary>
    [Export] public Color DeckColor { get; set; } = new(0.32f, 0.33f, 0.38f);

    /// <summary>The colour of the trim along the bottom of the deck's sides; it glows in it.</summary>
    [Export] public Color TrimColor { get; set; } = new(0.2f, 0.85f, 1f);

    /// <summary>How brightly the trim glows; above 1 the scene's glow blooms it, 0 leaves it unlit paint.</summary>
    [Export(PropertyHint.Range, "0,16,0.1")] public float TrimGlow { get; set; } = 3f;

    /// <summary>The highway to build. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _epoch++;
        foreach (var nodes in _built.Values)
            foreach (var node in nodes)
                node.QueueFree();
        _built.Clear();
        _pending.Clear();
        _drive = drive;
        _queued = drive.Revision;
        Materials();
        // The drive has not started: build all of it now.
        foreach (var (piece, chunks) in Geometry(drive, ImmutableHashSet.Create<RoadPiece>(ReferenceEqualityComparer.Instance)))
        {
            var nodes = _built[piece] = new List<Node>();
            foreach (var chunk in chunks)
                AddChunk(chunk, nodes);
        }
        WorkAhead(drive, dto.Outcomes);
    }

    /// <summary>
    /// The road, changed: built on past a fork, or dropped far behind the bike. Only what changed is built or freed.
    /// What is dropped is freed now; what is built on is added a few stretches a frame. Connect the driving root's
    /// <c>RouteChanged</c> here; it may be deferred, and a version older than the one built is ignored.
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
            var current = new HashSet<RoadPiece>(drive.Network.Pieces, ReferenceEqualityComparer.Instance);
            foreach (var gone in _built.Keys.Where(piece => !current.Contains(piece)).ToList())
            {
                foreach (var node in _built[gone])
                    node.QueueFree();
                _built.Remove(gone);
            }

            var (geometry, ms, cached) = await Built(drive);
            if (epoch != _epoch)
                return;
            foreach (var (piece, chunks) in geometry)
            {
                if (_built.ContainsKey(piece) || !current.Contains(piece))
                    continue;
                _built[piece] = new List<Node>();
                foreach (var chunk in chunks)
                    _pending.Enqueue((piece, chunk));
            }
            _queued = drive.Revision;

            RouteChangeTiming.Publish(EmitDomainEvent, "Highway.Geometry.Background", drive.Revision, ms);
            RouteChangeTiming.Publish(EmitDomainEvent, cached ? "Highway.Cached" : "Highway.Waited", drive.Revision, watch);
            WorkAhead(drive, outcomes);
        });
    }

    /// <summary>
    /// Lets go of the materials once out of the tree; they are made again if it builds once more. Work for a changed
    /// road may still be under way off the main thread, and what waits on it holds this node, so the materials would
    /// otherwise stay alive for as long as it runs, past the end of the game if it is quit then.
    /// </summary>
    public override void _ExitTree() => _road = _wall = _line = _deck = _trim = null;

    public override void _Process(double delta)
    {
        if (_pending.Count == 0)
            return;

        var watch = Stopwatch.StartNew();
        var added = 0;
        while (added < Math.Max(StretchesPerFrame, 1) && _pending.TryDequeue(out var next))
        {
            // A piece dropped while its stretches waited is not built.
            if (!_built.TryGetValue(next.Piece, out var nodes))
                continue;
            AddChunk(next.Chunk, nodes);
            added++;
        }

        if (added > 0)
            RouteChangeTiming.Publish(EmitDomainEvent, "Highway.Stretches", _drive?.Revision ?? 0, watch);
    }

    /// <summary>
    /// The geometry of every piece of <paramref name="drive"/>'s road not built yet: worked out ahead if it was,
    /// otherwise off the main thread now. How long that took, off the main thread, and whether it was worked out ahead.
    /// </summary>
    private async Task<(ImmutableList<(RoadPiece, ImmutableList<HighwayChunk>)> Geometry, double Ms, bool Cached)> Built(Drive drive)
    {
        if (_ahead is { } ahead)
        {
            try
            {
                foreach (var outcome in await ahead.Work)
                    if (ReferenceEquals(outcome.Drive, drive))
                        return (outcome.Geometry, outcome.Ms, true);
            }
            catch (Exception error)
            {
                GD.PushError($"{Name}: working out the road ahead failed; working it out now: {error}");
            }
        }

        var built = _built.Keys.ToImmutableHashSet<RoadPiece>(ReferenceEqualityComparer.Instance);
        return await Task.Run(() =>
        {
            var watch = Stopwatch.StartNew();
            var geometry = Geometry(drive, built);
            return (geometry, watch.Elapsed.TotalMilliseconds, false);
        });
    }

    /// <summary>
    /// Starts working out, off the main thread, the geometry of the road each outcome of the open split builds on, beyond
    /// what <paramref name="drive"/> has.
    /// </summary>
    private void WorkAhead(Drive drive, Task<ForkOutcomes?>? outcomes)
    {
        _ahead = null;
        if (outcomes is null)
            return;
        var have = drive.Network.Pieces.ToImmutableHashSet<RoadPiece>(ReferenceEqualityComparer.Instance);
        _ahead = new Ahead(Task.Run(async () =>
        {
            if (await outcomes is not { } both)
                return ImmutableList<Outcome>.Empty;
            return new[] { both.Near.Drive, both.Far.Drive }.Select(next =>
            {
                var watch = Stopwatch.StartNew();
                var geometry = Geometry(next, have);
                return new Outcome(next, geometry, watch.Elapsed.TotalMilliseconds);
            }).ToImmutableList();
        }));
    }

    /// <summary>The geometry of every piece of <paramref name="drive"/>'s road not in <paramref name="have"/>: safe off the main thread.</summary>
    private static ImmutableList<(RoadPiece, ImmutableList<HighwayChunk>)> Geometry(Drive drive, ImmutableHashSet<RoadPiece> have) =>
        drive.Network.Pieces
            .Where(piece => !have.Contains(piece))
            .Select(piece => (piece, PieceGeometry.Ranges(piece, ChunkLength)
                .Select(range => PieceGeometry.Build(piece, drive.Layout, range.Item1, range.Item2))
                .ToImmutableList()))
            .ToImmutableList();

    private void AddChunk(HighwayChunk chunk, List<Node> nodes)
    {
        var index = _index++;
        if (_road is null)
            Materials();
        var mesh = new ArrayMesh();
        mesh.AddSurface(chunk.Road, _road!);
        mesh.AddSurface(chunk.Walls, _wall!);
        mesh.AddSurface(chunk.Lines, _line!);
        mesh.AddSurface(chunk.Deck, _deck!);
        mesh.AddSurface(chunk.Trim, _trim!);
        Add(new MeshInstance3D { Name = $"Stretch{index}", Mesh = mesh }, nodes);

        if (!chunk.Walls.IsEmpty)
        {
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(chunk.Walls.Faces.Select(MeshDataExtensions.ToGodot).ToArray());
            var body = new StaticBody3D { Name = $"Walls{index}" };
            body.AddChild(new CollisionShape3D { Shape = shape });
            Add(body, nodes);
        }
    }

    private void Materials()
    {
        _road = Material(RoadColor, RoadRoughness);
        _wall = Material(WallColor);
        _line = Material(LineColor);
        _deck = Material(DeckColor);
        _trim = Glowing(TrimColor, TrimGlow);
    }

    private void Add(Node node, List<Node> nodes)
    {
        AddChild(node);
        nodes.Add(node);
    }

    private static StandardMaterial3D Material(Color color, float roughness = 0.9f) =>
        new() { AlbedoColor = color, Roughness = Mathf.Clamp(roughness, 0, 1) };

    private static StandardMaterial3D Glowing(Color color, float glow)
    {
        var material = Material(color);
        material.EmissionEnabled = glow > 0;
        material.Emission = color;
        material.EmissionEnergyMultiplier = glow;
        return material;
    }

    /// <summary>The geometry of the road one outcome builds on, and how long working it out took.</summary>
    private sealed record Outcome(Drive Drive, ImmutableList<(RoadPiece, ImmutableList<HighwayChunk>)> Geometry, double Ms);

    /// <summary>The geometry of the road both outcomes of the open split build on, being worked out.</summary>
    private sealed record Ahead(Task<ImmutableList<Outcome>> Work);
}
