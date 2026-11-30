#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Authoring;

/// <summary>
/// How often sign gantries span the drive's highway, authored as a <c>.tres</c>. Lengths are in metres. A
/// <c>GantriesNode</c> lays them out from it with <see cref="ToGantrySettings"/>; the same settings on the same drive
/// always give the same gantries and signs.
/// </summary>
[Tool]
[GlobalClass]
public partial class GantryResource : Resource
{
    private static readonly GantrySettings Defaults = new();

    private float _spacing = Defaults.Spacing;
    private float _spacingJitter = Defaults.SpacingJitter;
    private float _startClearance = Defaults.StartClearance;
    private float _endMargin = Defaults.EndMargin;

    /// <summary>The distance from one gantry to the next, before jitter.</summary>
    [ExportCategory("Placement")]
    [Export(PropertyHint.Range, "10,2000,1,or_greater,suffix:m")]
    public float Spacing { get => _spacing; set => Set(ref _spacing, value); }

    /// <summary>How much the distance to the next gantry strays, as a fraction: 0.4 is ±40%.</summary>
    [Export(PropertyHint.Range, "0,0.9,0.05")]
    public float SpacingJitter { get => _spacingJitter; set => Set(ref _spacingJitter, value); }

    /// <summary>How far either way of where the bike starts no gantry stands.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float StartClearance { get => _startClearance; set => Set(ref _startClearance, value); }

    /// <summary>How far in from either end of the highway the first and last gantry stand at least.</summary>
    [Export(PropertyHint.Range, "0,500,1,or_greater,suffix:m")]
    public float EndMargin { get => _endMargin; set => Set(ref _endMargin, value); }

    public GantrySettings ToGantrySettings() => new()
    {
        Spacing = Spacing,
        SpacingJitter = SpacingJitter,
        StartClearance = StartClearance,
        EndMargin = EndMargin,
    };

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
