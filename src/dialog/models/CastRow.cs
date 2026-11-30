using System;
using System.Collections.Immutable;
using System.Linq;

namespace InteractiveFiction.Dialog.Models;

/// <summary>Where one member of the cast stands: their slot's left edge and width, in the stage's units.</summary>
public sealed record CastSlot(float X, float Width);

/// <summary>
/// How the members of a dialogue's cast share the stage's width: each gets the same slot, as wide as the stage
/// allows when split between them but never wider than <c>maxShare</c> of it. The slots spread from the left edge to
/// the right edge with equal space between them; a lone member stands at the right edge when their order is positive,
/// otherwise at the left edge. The one who speaks grows out of their slot (<see cref="Speaking"/>), in front of the
/// others, without moving them.
/// </summary>
public static class CastRow
{
    /// <summary>
    /// The slots of <paramref name="count"/> members on a stage <paramref name="width"/> wide, left to right, each
    /// <c>min(1 / count, maxShare)</c> of the width (<paramref name="maxShare"/> is clamped to 0–1). Nobody, or a stage
    /// without width, has no slots. A lone member stands at the right edge when <paramref name="loneOrder"/> is
    /// positive, otherwise at the left edge. With two or more members, the order does not affect the slots.
    /// </summary>
    public static ImmutableList<CastSlot> Slots(int count, float width, float maxShare, int loneOrder = 0)
    {
        if (count <= 0 || !(width > 0f))
            return [];

        var share = MathF.Min(1f / count, Math.Clamp(maxShare, 0f, 1f));
        var slot = share * width;
        if (count == 1 && loneOrder > 0)
            return [new CastSlot(width - slot, slot)];

        var gap = count > 1 ? (width - slot * count) / (count - 1) : 0f;
        return Enumerable.Range(0, count).Select(index => new CastSlot(index * (slot + gap), slot)).ToImmutableList();
    }

    /// <summary>
    /// The slot of the member who speaks, grown out of their <paramref name="slot"/>: as many times wider as
    /// <paramref name="speakerShare"/> is of <paramref name="listenerShare"/> (both clamped to 0–1), centred on the slot,
    /// and moved back inside the stage <paramref name="width"/> wide if it would stick out. A speaker share at or below
    /// the listener share leaves the slot as it is. With a listener share of 0 the speaker is
    /// <paramref name="speakerShare"/> of the width.
    /// </summary>
    public static CastSlot Speaking(CastSlot slot, float width, float listenerShare, float speakerShare)
    {
        var listener = Math.Clamp(listenerShare, 0f, 1f);
        var speaker = Math.Clamp(speakerShare, 0f, 1f);
        if (speaker <= listener || !(width > 0f))
            return slot;

        var grown = MathF.Min(width, listener > 0f ? slot.Width * speaker / listener : speaker * width);
        var x = Math.Clamp(slot.X + slot.Width / 2f - grown / 2f, 0f, width - grown);
        return new CastSlot(x, grown);
    }
}
