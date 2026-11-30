using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>The shape of a lattice truss, in metres: a square-section box girder along its own X axis.</summary>
public sealed record TrussSettings
{
    /// <summary>How long the truss is, along X.</summary>
    public float Length { get; init; } = 16.8f;

    /// <summary>How wide its cross-section is, along Z.</summary>
    public float Width { get; init; } = 0.8f;

    /// <summary>How deep its cross-section is, along Y.</summary>
    public float Depth { get; init; } = 1f;

    /// <summary>How long one bay, from one set of ties to the next, is at most; the bays share the length evenly.</summary>
    public float BayLength { get; init; } = 1f;

    /// <summary>How thick the four chords along the corners are.</summary>
    public float ChordThickness { get; init; } = 0.12f;

    /// <summary>How thick the ties and diagonals between the chords are; never thicker than the chords.</summary>
    public float BraceThickness { get; init; } = 0.06f;

    /// <summary>How many bays the truss has.</summary>
    public int Bays => Math.Max(1, (int)MathF.Ceiling(Length / BayLength - 1e-3f));

    /// <summary>These settings with every value in a range a truss can be built with.</summary>
    public TrussSettings Sanitized()
    {
        var length = MathF.Max(Length, 0.1f);
        var width = MathF.Max(Width, 0.05f);
        var depth = MathF.Max(Depth, 0.05f);
        var chord = Math.Clamp(ChordThickness, 0.005f, MathF.Min(width, depth) / 2);
        return this with
        {
            Length = length,
            Width = width,
            Depth = depth,
            BayLength = MathF.Max(BayLength, 0.05f),
            ChordThickness = chord,
            BraceThickness = Math.Clamp(BraceThickness, 0.005f, chord),
        };
    }
}

/// <summary>
/// Builds a lattice truss: four chords along the corners of its cross-section, a square of ties around it at either
/// end and between every two bays, and a diagonal across every bay on each of its four faces, zig-zagging from bay to
/// bay (a Warren truss). It is centred on the origin and runs along X, filling
/// ±<see cref="TrussSettings.Length"/>/2 × ±<see cref="TrussSettings.Depth"/>/2 (Y) × ±<see cref="TrussSettings.Width"/>/2
/// (Z). Every member is a square-section beam, flat shaded.
/// </summary>
public static class TrussGeometry
{
    /// <summary>The truss <paramref name="settings"/> describe.</summary>
    public static MeshData Build(TrussSettings settings)
    {
        var s = settings.Sanitized();
        var buffer = new MeshBuffer();

        // Every member runs between the chords' centre lines, so the chords' outer faces are the truss's bounds.
        var x = s.Length / 2;
        var y = s.Depth / 2 - s.ChordThickness / 2;
        var z = s.Width / 2 - s.ChordThickness / 2;
        var corners = new[] { new Vector2(y, z), new Vector2(y, -z), new Vector2(-y, -z), new Vector2(-y, z) };

        foreach (var corner in corners)
            Beam(buffer, At(-x, corner), At(x, corner), s.ChordThickness, Vector3.UnitY);

        var inset = x - s.ChordThickness / 2;
        var bays = s.Bays;
        var stations = Enumerable.Range(0, bays + 1).Select(i => -inset + 2 * inset * i / bays).ToArray();
        foreach (var station in stations)
        {
            for (var i = 0; i < 4; i++)
            {
                var (a, b) = (corners[i], corners[(i + 1) % 4]);
                Beam(buffer, At(station, a), At(station, b), s.BraceThickness, FaceNormal(a, b));
            }
        }

        for (var bay = 0; bay < bays; bay++)
        {
            for (var i = 0; i < 4; i++)
            {
                var (a, b) = (corners[i], corners[(i + 1) % 4]);
                if (bay % 2 == 1)
                    (a, b) = (b, a);
                Beam(buffer, At(stations[bay], a), At(stations[bay + 1], b), s.BraceThickness, FaceNormal(a, b));
            }
        }

        return buffer.ToMeshData();
    }

    private static Vector3 At(float x, Vector2 corner) => new(x, corner.X, corner.Y);

    /// <summary>The outward normal of the face that holds corners <paramref name="a"/> and <paramref name="b"/>, as (Y, Z).</summary>
    private static Vector3 FaceNormal(Vector2 a, Vector2 b)
    {
        var middle = (a + b) / 2;
        return Vector3.Normalize(new Vector3(0, middle.X, middle.Y));
    }

    /// <summary>
    /// A square-section beam from <paramref name="p"/> to <paramref name="q"/>, <paramref name="thickness"/> across,
    /// with one pair of sides facing <paramref name="facing"/>, turned square to the beam.
    /// </summary>
    private static void Beam(MeshBuffer buffer, Vector3 p, Vector3 q, float thickness, Vector3 facing)
    {
        var axis = q - p;
        if (axis.LengthSquared() < 1e-10f)
            return;
        axis = Vector3.Normalize(axis);
        var u = facing - Vector3.Dot(facing, axis) * axis;
        if (u.LengthSquared() < 1e-8f)
            u = MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY - axis.Y * axis : Vector3.UnitZ - axis.Z * axis;
        u = Vector3.Normalize(u) * (thickness / 2);
        var v = Vector3.Normalize(Vector3.Cross(axis, u)) * (thickness / 2);

        Vector3[] around = [u + v, -u + v, -u - v, u - v];
        for (var i = 0; i < 4; i++)
        {
            var (a, b) = (around[i], around[(i + 1) % 4]);
            buffer.Quad(p + a, p + b, q + b, q + a, Vector3.Normalize(a + b));
        }

        buffer.Quad(p + around[0], p + around[1], p + around[2], p + around[3], -axis);
        buffer.Quad(q + around[0], q + around[1], q + around[2], q + around[3], axis);
    }
}
