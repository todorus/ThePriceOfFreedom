namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The shape of a headlight beam, as the picture its spot light projects: two pools of light side by side, one for
/// each lamp, so one light draws both. Seen from the light, across the beam (x, to its right) and up it (y), both from
/// −1 to 1; the beam's edge is the circle of radius 1.
/// </summary>
public static class HeadlightPattern
{
    /// <summary>
    /// How bright the beam is at (<paramref name="x"/>, <paramref name="y"/>), from 0 to 1. Each pool is centred
    /// <paramref name="separation"/> / 2 to either side of the middle and is as large as fits in the beam; it is fully
    /// lit up to <c>1 − softness</c> of the way to its edge and fades out smoothly beyond. Where the pools overlap, the
    /// brighter counts. Outside the beam it is dark.
    /// </summary>
    /// <param name="separation">How far apart the pools are, from 0 (one pool in the middle) to 1.</param>
    /// <param name="softness">How softly each pool fades out, from 0 (a hard edge) to 1.</param>
    public static float Intensity(float x, float y, float separation, float softness)
    {
        var centre = Math.Clamp(separation, 0, 1) / 2;
        var radius = 1 - centre;
        var near = MathF.Abs(MathF.Abs(x) - centre);
        var distance = MathF.Sqrt(near * near + y * y) / radius;
        return Falloff(distance, Math.Clamp(softness, 0, 1));
    }

    private static float Falloff(float distance, float softness)
    {
        if (distance >= 1)
            return 0;
        var edge = 1 - softness;
        if (distance <= edge)
            return 1;
        var t = (distance - edge) / softness;
        return 1 - t * t * (3 - 2 * t);
    }
}
