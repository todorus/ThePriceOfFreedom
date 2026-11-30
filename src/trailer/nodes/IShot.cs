#nullable enable

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// One shot of the reel: a still (one frame) or a camera move (a frame for every step along it). The root of every
/// direct child of a <see cref="ShotReelNode"/> that is a shot implements it.
/// </summary>
public interface IShot
{
    /// <summary>What the shot is called; its files are named after it.</summary>
    string ShotName { get; }

    /// <summary>How many frames it has: 1 for a still.</summary>
    int Frames { get; }

    /// <summary>Shows <paramref name="frame"/> of the shot through the viewport's camera.</summary>
    void Show(int frame);
}
