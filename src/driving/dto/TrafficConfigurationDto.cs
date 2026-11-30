#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Dto;

/// <summary>
/// A stable configuration snapshot. A missing road disables simulation. A new <see cref="Generation"/> is a new drive and
/// starts the traffic over; the same generation at a newer <see cref="Revision"/> is the same drive with its road built
/// on, and keeps the cars on it.
/// </summary>
public partial class TrafficConfigurationDto : RefCounted
{
    public long Generation { get; init; }
    public int Revision { get; init; }
    public Drive? Drive { get; init; }
    public TrafficRoad? Road { get; init; }
}
