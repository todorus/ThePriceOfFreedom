using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The road of a drive as far as it has been built: its sections, how their lanes link up, the pieces it is drawn
/// from, and its splits. It grows as the bike takes forks (<see cref="RouteGenerator"/>), and every change gives it a new
/// <see cref="Revision"/>.
/// </summary>
/// <param name="Direction">Which way the journey runs.</param>
/// <param name="Layout">The full-width highway's cross-section; a branch has half its lanes.</param>
/// <param name="Sections">Every section, by id.</param>
/// <param name="Pieces">What the road is built from.</param>
/// <param name="Links">Where every lane carries on.</param>
/// <param name="Forks">Every split, by id.</param>
/// <param name="Revision">Counts the changes; higher is newer.</param>
/// <param name="NextId">The id the next section or split gets.</param>
public sealed record RouteNetwork(
    TravelDirection Direction,
    HighwayLayout Layout,
    ImmutableSortedDictionary<int, RoadSection> Sections,
    ImmutableList<RoadPiece> Pieces,
    ImmutableList<LaneLink> Links,
    ImmutableSortedDictionary<int, Fork> Forks,
    int Revision,
    int NextId)
{
    /// <summary>
    /// For every track, the lane of the full-width highway whose traffic speed it keeps: its lane where it starts on a
    /// full-width road, or, for a road that merges in, the lane it merges into. A track keeps one speed all along, so
    /// its traffic never runs into itself.
    /// </summary>
    public ImmutableSortedDictionary<int, int> TrackRanks { get; init; } = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>The id the next track gets.</summary>
    public int NextTrack { get; init; }

    /// <summary>A road with nothing on it yet.</summary>
    public static RouteNetwork Empty(TravelDirection direction, HighwayLayout layout) => new(
        direction, layout.Sanitized(), ImmutableSortedDictionary<int, RoadSection>.Empty, [], [],
        ImmutableSortedDictionary<int, Fork>.Empty, 0, 0);

    /// <summary>The section the drive starts on.</summary>
    public RoadSection First => Sections.Values.First();

    /// <summary>The split ahead that the bike has not taken yet, if there is one.</summary>
    public Fork? OpenFork => Forks.Values.FirstOrDefault(fork => fork.Taken is null);

    /// <summary>The split that ends <paramref name="section"/>, if one does.</summary>
    public Fork? ForkAfter(int section) => Forks.Values.FirstOrDefault(fork => fork.Parent == section);

    /// <summary>The split whose branch <paramref name="section"/> is, if it is one.</summary>
    public Fork? ForkOf(int section) => Forks.Values.FirstOrDefault(fork => fork.SideOf(section) is not null);

    /// <summary>Where <paramref name="lane"/> of <paramref name="section"/> carries on, if it does.</summary>
    public LaneLink? Next(int section, int lane) =>
        Links.FirstOrDefault(link => link.FromSection == section && link.FromLane == lane) is var link
        && link != default ? link : null;

    /// <summary>Where <paramref name="lane"/> of <paramref name="section"/> comes from, if it does.</summary>
    public LaneLink? Previous(int section, int lane) =>
        Links.FirstOrDefault(link => link.ToSection == section && link.ToLane == lane) is var link
        && link != default ? link : null;

    /// <summary>The sections the lanes of <paramref name="section"/> run into.</summary>
    public IEnumerable<int> After(int section) =>
        Links.Where(link => link.FromSection == section).Select(link => link.ToSection).Distinct();

    /// <summary>The sections whose lanes run into <paramref name="section"/>.</summary>
    public IEnumerable<int> Before(int section) =>
        Links.Where(link => link.ToSection == section).Select(link => link.FromSection).Distinct();

    /// <summary>The point <paramref name="t"/> into <paramref name="section"/> and <paramref name="offset"/> to its side.</summary>
    public RoutePoint At(int section, float t, float offset) => new(section, t, offset, Sections[section].PathStart + t);

    /// <summary>
    /// Where on the road <paramref name="point"/> is. With a <paramref name="hint"/>, a recent place of the same point,
    /// only its section, the ones either side and the ones alongside it are searched; without one, every section is.
    /// Alongside are the other roads carrying on from the same section, such as the other branch of a split, so a bike
    /// that changes branch before the nose is found on the one it changed to. The road whose surface the point is on
    /// wins; where two overlap, as where a road splits, the one whose spine is nearer.
    /// </summary>
    public RoutePoint Locate(Vector2 point, RoutePoint? hint = null)
    {
        IEnumerable<int> candidates = hint is { } near && Sections.ContainsKey(near.Section)
            ? new[] { near.Section }.Concat(After(near.Section)).Concat(Before(near.Section))
                .Concat(After(near.Section).SelectMany(After)).Concat(Before(near.Section).SelectMany(After))
                .Distinct().Where(Sections.ContainsKey)
            : Sections.Keys;

        RoutePoint best = default;
        var bestScore = float.MaxValue;
        var bestOffset = float.MaxValue;
        foreach (var id in candidates)
        {
            var section = Sections[id];
            var frame = section.Frame;
            var projected = frame.Project(point, hint is { } h && h.Section == id ? h.T : null);
            var t = projected.Distance;
            var overshoot = 0f;
            if (t >= frame.Length - 1e-3f)
                overshoot = MathF.Max(Vector2.Dot(point - frame.PointAt(frame.Length, 0), frame.Forward(frame.Length)), 0);
            else if (t <= 1e-3f)
                overshoot = MathF.Max(Vector2.Dot(frame.PointAt(0, 0) - point, frame.Forward(0)), 0);
            var score = overshoot + MathF.Max(MathF.Abs(projected.Offset) - section.Reach(Layout), 0);
            var offset = MathF.Abs(projected.Offset);
            if (score < bestScore - 1e-3f || (score <= bestScore + 1e-3f && offset < bestOffset))
            {
                bestScore = score;
                bestOffset = offset;
                best = new RoutePoint(id, t, projected.Offset, section.PathStart + t);
            }
        }

        return best;
    }

    /// <summary>The spine's own tangent at <paramref name="point"/>: towards screen right, whichever way the journey runs.</summary>
    public Vector2 Tangent(RoutePoint point)
    {
        var frame = Sections[point.Section].Frame;
        return frame.Spine.TangentAt(frame.SpineDistance(point.T));
    }

    /// <summary>
    /// The middle of the road <paramref name="along"/> further on from <paramref name="point"/>: one place for every road
    /// it can be on by then, such as both branches of a split ahead. Where the road ends, its end.
    /// </summary>
    public IReadOnlyList<Vector2> Ahead(RoutePoint point, float along)
    {
        var found = new List<Vector2>();
        void Walk(int id, float t, int depth)
        {
            var section = Sections[id];
            var next = After(id).Where(Sections.ContainsKey).ToList();
            if (t <= section.Length || next.Count == 0 || depth > 8)
            {
                found.Add(section.Frame.PointAt(MathF.Min(t, section.Length), 0));
                return;
            }

            foreach (var after in next)
                Walk(after, t - section.Length, depth + 1);
        }

        if (Sections.ContainsKey(point.Section))
            Walk(point.Section, point.T + MathF.Max(along, 0), 0);
        return found;
    }
}
