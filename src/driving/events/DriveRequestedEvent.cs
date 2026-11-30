#nullable enable

using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Driving.Events;

/// <summary>
/// Starts a drive of <paramref name="Distance"/> metres of full-width road that splits <paramref name="Forks"/> times;
/// the junctions of the splits come on top of the distance. A drive is 3000 m with 2 forks unless asked otherwise. It
/// is what the driving scene starts from: pass it as the
/// <c>Argument</c> of the <c>SceneChangeRequestedEvent</c> that opens the scene. Once the bike has arrived, the scene
/// goes on to <paramref name="ReturnScene"/>, such as the city map a mission set off from, or, without one, to the
/// arrival's own next scene (the start menu). With a <paramref name="TimeLimit"/>, the drive counts down from it until the
/// bike arrives; without one, it has no deadline. <paramref name="Destination"/> is the location the drive ends at, such
/// as a mission's, where the player is once it is over; a drive without one, such as the start menu's test drive, ends
/// nowhere in particular. With a <paramref name="Seed"/>, the drive is laid out from it, so the same drive can be played
/// again; without one, the drive rolls a fresh seed and is a new drive every time. The seed never changes the distance
/// or the forks: only how the road weaves and joins up again, which fork is correct, and the traffic, gantries and
/// skyline. <paramref name="Direction"/> is which way the journey runs across the screen, to the right unless asked
/// otherwise; going left, the road, its traffic and the HUD are mirrored.
/// </summary>
public sealed record DriveRequestedEvent(
    float Distance = 3000f,
    int Forks = 2,
    string? ReturnScene = null,
    System.TimeSpan? TimeLimit = null,
    LocationId? Destination = null,
    int? Seed = null,
    TravelDirection Direction = TravelDirection.Right)
    : IDomainEvent;
