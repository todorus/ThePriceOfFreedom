#nullable enable

using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Dto;

/// <summary>Carries a <see cref="Drive"/> from the driving scene's root to the parts that play it, through a signal.</summary>
/// <remarks>Reference counted, so the drive is freed once no part holds it.</remarks>
public partial class DriveDto : RefCounted
{
    public Drive? Value { get; set; }

    /// <summary>
    /// What <see cref="Value"/> becomes on either side of its open split (<see cref="Drive.Outcomes"/>), being worked
    /// out off the main thread; its result is none on a drive with no split open. When the bike takes the fork, the
    /// drive handed on is the very <see cref="Drive"/> of the side taken, so a part of the scene that needs time to take
    /// in a changed road can work out what it does with both ahead, off the main thread, and find its own work for the
    /// drive it is handed by reference. None when the drive's outcomes are not being worked out.
    /// </summary>
    public Task<ForkOutcomes?>? Outcomes { get; set; }
}
