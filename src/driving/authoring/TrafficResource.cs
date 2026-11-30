#nullable enable

using System.Collections.Generic;
using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>
/// Traffic formation and behaviour, independent of the drive and car geometry. Which formation a drive gets follows from
/// the drive's own seed (<c>Drive.SeedFor</c>).
/// </summary>
[Tool]
[GlobalClass]
public partial class TrafficResource : Resource
{
    private static readonly TrafficSettings Defaults = new();

    private float[] _laneSpeeds = Defaults.LaneSpeeds.AsSpan().ToArray();
    private float _slotLength = Defaults.SlotLength;
    private float _density = Defaults.Density;
    private float _minGap = Defaults.MinGap;
    private float _spawnAhead = Defaults.SpawnAhead;
    private float _spawnBehind = Defaults.SpawnBehind;
    private float _startClearance = Defaults.StartClearance;
    private float _laneChangeChance = Defaults.LaneChangeChance;
    private float _laneChangeTime = Defaults.LaneChangeTime;
    private float _lineMargin = Defaults.LineMargin;
    private float _trapDelayMin = Defaults.TrapDelayMin;
    private float _trapDelayMax = Defaults.TrapDelayMax;

    /// <summary>
    /// The speed of every lane, in metres per second, from the slow lane (right of the direction of travel) to the fast
    /// lane. Every car in a lane drives at its speed. Lanes beyond the list drive at the last speed.
    /// </summary>
    [ExportCategory("Traffic")]
    [Export]
    public float[] LaneSpeeds
    {
        get => _laneSpeeds;
        set
        {
            // Arrays emit unconditionally: the Inspector may write back the same instance it was handed.
            _laneSpeeds = value ?? [];
            EmitChanged();
        }
    }

    /// <summary>The length of road each possible car has to itself, in its lane.</summary>
    [Export(PropertyHint.Range, "5,200,0.5,or_greater,suffix:m")]
    public float SlotLength { get => _slotLength; set => Set(ref _slotLength, value); }

    /// <summary>How likely a slot holds a car: 0 is an empty road, 1 a full one.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float Density { get => _density; set => Set(ref _density, value); }

    /// <summary>The least space between two cars in the same lane, bumper to bumper.</summary>
    [Export(PropertyHint.Range, "0,50,0.5,suffix:m")]
    public float MinGap { get => _minGap; set => Set(ref _minGap, value); }

    /// <summary>How far ahead of the bike cars exist; keep it beyond the edge of the screen.</summary>
    [Export(PropertyHint.Range, "10,2000,5,or_greater,suffix:m")]
    public float SpawnAhead { get => _spawnAhead; set => Set(ref _spawnAhead, value); }

    /// <summary>How far behind the bike cars exist; keep it beyond the edge of the screen.</summary>
    [Export(PropertyHint.Range, "10,2000,5,or_greater,suffix:m")]
    public float SpawnBehind { get => _spawnBehind; set => Set(ref _spawnBehind, value); }

    /// <summary>How far around the bike's starting point the road starts out empty.</summary>
    [Export(PropertyHint.Range, "0,500,1,suffix:m")]
    public float StartClearance { get => _startClearance; set => Set(ref _startClearance, value); }

    /// <summary>
    /// How likely a car is to try to change into a lane beside it, once every second. It only does when that lane has
    /// room for it; the bike does not count, so a bike riding on a lane line gets pushed off it.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.01,suffix:/s")]
    public float LaneChangeChance { get => _laneChangeChance; set => Set(ref _laneChangeChance, value); }

    /// <summary>How long a car takes to move over into the lane beside it; keep it well above the bike's.</summary>
    [Export(PropertyHint.Range, "0.1,20,0.1,or_greater,suffix:s")]
    public float LaneChangeTime { get => _laneChangeTime; set => Set(ref _laneChangeTime, value); }

    /// <summary>
    /// How close to the line between two lanes the bike counts as riding it. Neither lane's cars reach within
    /// (lane width − car width) / 2 of the line; keep this a little under that, for the bike's own width.
    /// </summary>
    [Export(PropertyHint.Range, "0,4,0.05,suffix:m")]
    public float LineMargin { get => _lineMargin; set => Set(ref _lineMargin, value); }

    /// <summary>The least time the bike rides a line before the traffic sets a trap for it.</summary>
    [Export(PropertyHint.Range, "0,30,0.1,or_greater,suffix:s")]
    public float TrapDelayMin { get => _trapDelayMin; set => Set(ref _trapDelayMin, value); }

    /// <summary>The most time the bike rides a line before the traffic sets a trap for it.</summary>
    [Export(PropertyHint.Range, "0,30,0.1,or_greater,suffix:s")]
    public float TrapDelayMax { get => _trapDelayMax; set => Set(ref _trapDelayMax, value); }

    /// <summary>Snapshot these settings using the car scene's collision dimensions.</summary>
    public TrafficSettings ToTrafficSettings(Vector3 bounds) =>
        new()
        {
            LaneSpeeds = LaneSpeeds.ToImmutableArray(),
            SlotLength = SlotLength,
            Density = Density,
            MinGap = MinGap,
            CarWidth = bounds.X,
            CarHeight = bounds.Y,
            CarLength = bounds.Z,
            SpawnAhead = SpawnAhead,
            SpawnBehind = SpawnBehind,
            StartClearance = StartClearance,
            LaneChangeChance = LaneChangeChance,
            LaneChangeTime = LaneChangeTime,
            LineMargin = LineMargin,
            TrapDelayMin = TrapDelayMin,
            TrapDelayMax = TrapDelayMax,
        };

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
