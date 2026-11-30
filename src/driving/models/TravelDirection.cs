namespace InteractiveFiction.Driving.Models;

/// <summary>
/// Which way a journey runs across the screen. The highway's spine always runs towards screen right, so a journey to
/// the right travels with it, from its start to its end, and a journey to the left against it. All traffic flows the
/// same way as the journey.
/// </summary>
public enum TravelDirection
{
    Right = 0,
    Left = 1,
}

public static class TravelDirectionExtensions
{
    /// <summary>+1 when travelling along the spine, −1 when travelling against it.</summary>
    public static int Sign(this TravelDirection direction) => direction == TravelDirection.Left ? -1 : 1;

    /// <summary>Where along a spine of <paramref name="length"/> a journey starts, <paramref name="margin"/> in from its end.</summary>
    public static float StartOn(this TravelDirection direction, float length, float margin)
    {
        var inset = Math.Clamp(margin, 0, length);
        return direction == TravelDirection.Left ? length - inset : inset;
    }
}
