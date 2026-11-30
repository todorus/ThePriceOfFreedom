using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>One gantry across the highway: where it stands and which way the traffic under it runs.</summary>
/// <param name="Index">Its place in the row of gantries along the spine, from its start.</param>
/// <param name="Distance">How far along the spine it stands.</param>
/// <param name="Position">The point on the spine it stands over, as (X, Z) of the world.</param>
/// <param name="Forward">
/// The unit direction of travel under it, as (X, Z): its signs face the other way, towards the drivers coming at them.
/// </param>
/// <param name="Seed">Picks its signs (<see cref="SignPick"/>).</param>
public sealed record GantryPlacement(int Index, float Distance, Vector2 Position, Vector2 Forward, int Seed)
{
    /// <summary>The section of road it spans; <see cref="Distance"/> is along that section's spine.</summary>
    public int Section { get; init; }
}

/// <summary>
/// Spans the highway with a sign gantry now and then: one every <see cref="GantrySettings.Spacing"/>, give or take
/// <see cref="GantrySettings.SpacingJitter"/>, along every full-width stretch of road, from
/// <see cref="GantrySettings.EndMargin"/> in from either end of it. None stands over a branch or a road merging in,
/// which are narrower, nor where new lanes are still opening, nor within <see cref="GantrySettings.StartClearance"/> of
/// where the bike starts. A gantry stands square to the spine and faces the drive's direction of travel. The same drive
/// and settings always give the same gantries, and a stretch keeps its gantries as the road is built on.
/// </summary>
public static class GantryLayout
{
    private const ulong SectionSalt = 211;

    /// <summary>The gantries along the road of <paramref name="drive"/>, as far as it is built.</summary>
    public static ImmutableList<GantryPlacement> Place(Drive drive, GantrySettings settings)
    {
        var s = settings.Sanitized();
        var network = drive.Network;
        var placements = ImmutableList.CreateBuilder<GantryPlacement>();

        foreach (var section in network.Sections.Values.Where(section =>
                     section.Role == SectionRole.Trunk && section.Lanes == network.Layout.LaneCount))
        {
            var frame = section.Frame;
            var spine = frame.Spine;
            var sign = frame.Direction.Sign();
            var opening = Enumerable.Range(0, section.Lanes).Max(section.LaneStart);
            var start = section.Id == drive.Start.Section ? frame.SpineDistance(drive.Start.T) : (float?)null;

            // The section the drive starts on lays its gantries out as the highway of a drive that never splits.
            var random = new Random(section.Id == drive.Start.Section
                ? s.Seed
                : (int)(TrafficPattern.Unit(s.Seed, section.Id, 0, SectionSalt) * int.MaxValue));
            for (var distance = s.EndMargin + Step(s, random) / 2; distance <= spine.Length - s.EndMargin; distance += Step(s, random))
            {
                var seed = random.Next();
                if (start is { } bike && MathF.Abs(distance - bike) < s.StartClearance)
                    continue;
                if (frame.T(distance) < opening + s.EndMargin && opening > 0)
                    continue;
                placements.Add(new GantryPlacement(
                    placements.Count, distance, spine.PositionAt(distance), spine.TangentAt(distance) * sign, seed)
                {
                    Section = section.Id,
                });
            }
        }

        return placements.ToImmutable();
    }

    private static float Step(GantrySettings s, Random random) =>
        s.Spacing * (1 + s.SpacingJitter * (2 * random.NextSingle() - 1));
}
