namespace InteractiveFiction.Trailer.Models;

/// <summary>How a camera move speeds up and slows down along its path.</summary>
public enum ShotEase
{
    /// <summary>At an even pace all along.</summary>
    Linear = 0,

    /// <summary>Starting slowly, fastest in the middle, and settling at the end.</summary>
    InOut = 1,

    /// <summary>Starting slowly and ending at full pace.</summary>
    In = 2,

    /// <summary>Starting at full pace and settling at the end.</summary>
    Out = 3,
}

/// <summary>The frames of a shot: how far along its move each one is, and what file each is saved as.</summary>
public static class ShotMove
{
    /// <summary>
    /// How far along the move, from 0 to 1, frame <paramref name="frame"/> of <paramref name="frames"/> is: the first
    /// frame at its start, the last at its end. A shot of one frame is at its start.
    /// </summary>
    public static float Progress(int frame, int frames, ShotEase ease)
    {
        if (frames <= 1)
            return 0;
        var u = Math.Clamp((float)frame / (frames - 1), 0, 1);
        return ease switch
        {
            ShotEase.InOut => u * u * (3 - 2 * u),
            ShotEase.In => u * u,
            ShotEase.Out => 1 - (1 - u) * (1 - u),
            _ => u,
        };
    }

    /// <summary>
    /// The file, relative to the output folder, that frame <paramref name="frame"/> of the shot called
    /// <paramref name="shot"/> is saved as: <c>shot.png</c> for a still, <c>shot/shot_0000.png</c> and on for a move.
    /// </summary>
    public static string FileName(string shot, int frame, int frames)
    {
        var name = SafeName(shot);
        return frames <= 1 ? $"{name}.png" : $"{name}/{name}_{Math.Max(frame, 0):0000}.png";
    }

    /// <summary><paramref name="name"/> with every character a file name cannot safely hold replaced by <c>_</c>.</summary>
    public static string SafeName(string name)
    {
        var chars = (string.IsNullOrWhiteSpace(name) ? "shot" : name.Trim())
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')
            .ToArray();
        var safe = new string(chars).Trim('.');
        return safe.Length == 0 ? "shot" : safe;
    }
}
