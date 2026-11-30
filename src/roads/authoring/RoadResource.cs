#nullable enable

using Godot;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Roads.Authoring;

/// <summary>
/// A road between two nodes of a <see cref="RoadNetworkResource"/>. Roads have no direction, so which end is
/// <see cref="From"/> does not matter.
/// </summary>
[Tool]
[GlobalClass]
public partial class RoadResource : Resource
{
    private RoadNodeResource? _from;
    private RoadNodeResource? _to;

    [ExportCategory("Ends")]
    [Export]
    public RoadNodeResource? From
    {
        get => _from;
        set
        {
            if (ReferenceEquals(_from, value))
                return;
            _from = value;
            EmitChanged();
        }
    }

    [Export]
    public RoadNodeResource? To
    {
        get => _to;
        set
        {
            if (ReferenceEquals(_to, value))
                return;
            _to = value;
            EmitChanged();
        }
    }

    /// <summary>The road, or <c>null</c> while one of its ends is unassigned.</summary>
    public Road? ToRoad() =>
        From is null || To is null ? null : new Road(new RoadNodeId(From.Id ?? ""), new RoadNodeId(To.Id ?? ""));
}
