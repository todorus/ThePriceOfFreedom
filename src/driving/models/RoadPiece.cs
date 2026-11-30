using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>Part of a <see cref="RoadPiece"/>: something built along it, its offsets in the piece's frame.</summary>
public abstract record PieceElement;

/// <summary>Road surface between two offsets, <paramref name="Low"/> (screen down) and <paramref name="High"/>.</summary>
public sealed record SurfaceElement(Taper Low, Taper High) : PieceElement;

/// <summary>
/// A wall whose inner face, the one towards the road, runs along <paramref name="Inner"/>; it is
/// <see cref="HighwayLayout.WallThickness"/> thick towards <paramref name="Outward"/> (+1 screen up, −1 screen down).
/// </summary>
/// <param name="CapStart">Whether its end at the piece's start is closed, where the wall starts out of nothing.</param>
/// <param name="CapEnd">Whether its end at the piece's end is closed, where the wall stops.</param>
public sealed record WallElement(Taper Inner, int Outward, bool CapStart = false, bool CapEnd = false) : PieceElement;

/// <summary>A painted line along <paramref name="Offset"/>, solid or dashed.</summary>
public sealed record LineElement(Taper Offset, bool Dashed) : PieceElement;

/// <summary>
/// The rounded front of two walls that meet, where a road splits: a half round, <paramref name="Radius"/> across,
/// facing the piece's start, centred <paramref name="At"/> into the piece's frame and <paramref name="Offset"/> to its
/// side, as tall as the walls. It is built with the piece's first stretch if it stands before the piece, and with its
/// last if it stands past it. Its sides meet the walls' inner faces, so the walls look as if they close in on it, and a bike
/// that runs into it anywhere but dead centre glances off it into one road or the other.
/// </summary>
public sealed record NoseElement(float At, float Offset, float Radius) : PieceElement;

/// <summary>
/// A wall across the road, closing it, at the piece's start (<paramref name="AtEnd"/> false) or end, from
/// <paramref name="Low"/> to <paramref name="High"/>: the outer faces of the walls either side. It stands outside the
/// piece, so the road runs right up to it.
/// </summary>
public sealed record CapElement(bool AtEnd, float Low, float High) : PieceElement;

/// <summary>
/// A stretch of road to build: from <paramref name="From"/> to <paramref name="To"/> into <paramref name="Frame"/>,
/// with what <paramref name="Elements"/> says stands on it. Pieces are what the highway is drawn and made solid from; a
/// <see cref="RoadSection"/> is what drives on it.
/// </summary>
/// <param name="Owner">The section it belongs to: it goes when that section is pruned.</param>
public sealed record RoadPiece(int Owner, RoadFrame Frame, float From, float To, ImmutableList<PieceElement> Elements)
{
    /// <summary>How long the piece is.</summary>
    public float Length => To - From;
}

/// <summary>Builds the elements of the usual kinds of road.</summary>
public static class RoadPieces
{
    /// <summary>
    /// The lines of <paramref name="lanes"/> lanes side by side around <paramref name="centre"/>: solid along their outer
    /// edges where <paramref name="lowEdge"/> and <paramref name="highEdge"/> ask, dashed between them.
    /// </summary>
    public static IEnumerable<PieceElement> Lines(Taper centre, int lanes, HighwayLayout layout, bool lowEdge = true, bool highEdge = true)
    {
        var half = lanes * layout.LaneWidth / 2;
        if (lowEdge)
            yield return new LineElement(centre - half, false);
        if (highEdge)
            yield return new LineElement(centre + half, false);
        for (var lane = 1; lane < lanes; lane++)
            yield return new LineElement(centre + (lane * layout.LaneWidth - half), true);
    }

    /// <summary>
    /// A plain road of <paramref name="lanes"/> lanes around <paramref name="centre"/>, a shoulder and a wall either side,
    /// with the walls' ends closed where asked.
    /// </summary>
    public static ImmutableList<PieceElement> Plain(
        Taper centre,
        int lanes,
        HighwayLayout layout,
        (bool Start, bool End) lowWallCaps = default,
        (bool Start, bool End) highWallCaps = default)
    {
        var edge = lanes * layout.LaneWidth / 2 + layout.ShoulderWidth;
        return
        [
            new SurfaceElement(centre - edge, centre + edge),
            new WallElement(centre - edge, -1, lowWallCaps.Start, lowWallCaps.End),
            new WallElement(centre + edge, 1, highWallCaps.Start, highWallCaps.End),
            .. Lines(centre, lanes, layout),
        ];
    }

    /// <summary>A wall across a road of <paramref name="lanes"/> lanes around <paramref name="centre"/>.</summary>
    public static CapElement Cap(bool atEnd, float centre, int lanes, HighwayLayout layout)
    {
        var reach = lanes * layout.LaneWidth / 2 + layout.ShoulderWidth + layout.WallThickness;
        return new CapElement(atEnd, centre - reach, centre + reach);
    }
}
