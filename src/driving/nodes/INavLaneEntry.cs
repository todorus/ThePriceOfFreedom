#nullable enable

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// What <see cref="NavIconsNode"/> hands each lane it shows: whether the lane is one of the correct fork's, and whether
/// it shows mirrored, on a drive to screen left. The root of its <c>Lane</c> scene implements it, and shows the lane
/// however it likes.
/// </summary>
public interface INavLaneEntry
{
    /// <summary>
    /// The lane to show: one of the correct fork's, or of the fork that leads onto a detour; <paramref name="mirrored"/>
    /// left to right, pointing to screen left, or not.
    /// </summary>
    void ShowLane(bool correct, bool mirrored);
}
