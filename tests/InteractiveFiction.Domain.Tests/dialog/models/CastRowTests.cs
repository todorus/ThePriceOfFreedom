using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class CastRowTests
{
    private const float Width = 1000f;
    private const float MaxShare = 0.4f;

    private static void AssertSlots(IReadOnlyList<CastSlot> actual, params (float X, float Width)[] expected)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].X, actual[i].X, 0.01f);
            Assert.Equal(expected[i].Width, actual[i].Width, 0.01f);
        }
    }

    [Fact]
    public void Slots_ALoneMember_TakesTheMaximumShare_AtTheLeftEdge() =>
        AssertSlots(CastRow.Slots(1, Width, MaxShare), (0f, 400f));

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void Slots_ALoneMember_WithPositiveOrder_StandsAtTheRightEdge(int order) =>
        AssertSlots(CastRow.Slots(1, Width, MaxShare, order), (600f, 400f));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Slots_ALoneMember_WithNonPositiveOrder_StandsAtTheLeftEdge(int order) =>
        AssertSlots(CastRow.Slots(1, Width, MaxShare, order), (0f, 400f));

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Slots_MultipleMembers_AreUnaffectedByLoneOrder(int count) =>
        Assert.Equal(CastRow.Slots(count, Width, MaxShare), CastRow.Slots(count, Width, MaxShare, 1));

    [Theory]
    [InlineData(2f, 0f, 1000f)]
    [InlineData(1f, 0f, 1000f)]
    [InlineData(0f, 1000f, 0f)]
    [InlineData(-1f, 1000f, 0f)]
    public void Slots_ALonePositiveOrderMember_ClampsTheMaximumShare(float share, float x, float width) =>
        AssertSlots(CastRow.Slots(1, Width, share, 1), (x, width));

    [Theory]
    [InlineData(0, Width)]
    [InlineData(-1, Width)]
    [InlineData(1, 0f)]
    [InlineData(1, -1f)]
    [InlineData(1, float.NaN)]
    public void Slots_WithPositiveOrder_StillRequireMembersAndPositiveWidth(int count, float width) =>
        Assert.Empty(CastRow.Slots(count, width, MaxShare, 1));

    [Fact]
    public void Slots_TwoMembers_TakeTheMaximumShareEach_SpreadToBothEdges() =>
        AssertSlots(CastRow.Slots(2, Width, MaxShare), (0f, 400f), (600f, 400f));

    [Fact]
    public void Slots_ThreeMembers_ShareTheWidth_WithoutAGap() =>
        AssertSlots(CastRow.Slots(3, Width, MaxShare), (0f, 333.33f), (333.33f, 333.33f), (666.67f, 333.33f));

    [Fact]
    public void Slots_FourMembers_TakeAQuarterEach() =>
        AssertSlots(CastRow.Slots(4, Width, MaxShare), (0f, 250f), (250f, 250f), (500f, 250f), (750f, 250f));

    [Fact]
    public void Slots_ClampTheMaximumShare()
    {
        AssertSlots(CastRow.Slots(1, Width, 2f), (0f, 1000f));
        AssertSlots(CastRow.Slots(2, Width, -1f), (0f, 0f), (1000f, 0f));
    }

    [Fact]
    public void Slots_OfNobody_OrOnAStageWithoutWidth_AreNone()
    {
        Assert.Empty(CastRow.Slots(0, Width, MaxShare));
        Assert.Empty(CastRow.Slots(2, 0f, MaxShare));
    }

    private const float Listener = 0.3f;
    private const float Speaker = 0.4f;

    private static CastSlot Speaking(int count, int index) =>
        CastRow.Speaking(CastRow.Slots(count, Width, Listener)[index], Width, Listener, Speaker);

    private static void AssertSlot(CastSlot actual, float x, float width)
    {
        Assert.Equal(x, actual.X, 0.01f);
        Assert.Equal(width, actual.Width, 0.01f);
    }

    [Fact]
    public void Speaking_ALoneSpeaker_GrowsToTheSpeakerShare_RightwardFromTheEdge() =>
        AssertSlot(Speaking(1, 0), 0f, 400f);

    [Fact]
    public void Speaking_ALonePositiveOrderSpeaker_GrowsLeftwardFromTheRightEdge() =>
        AssertSlot(CastRow.Speaking(CastRow.Slots(1, Width, Listener, 1)[0], Width, Listener, Speaker), 600f, 400f);

    [Fact]
    public void Speaking_ALonePositiveOrderSpeaker_WithoutAListenerShare_GrowsLeftward() =>
        AssertSlot(CastRow.Speaking(CastRow.Slots(1, Width, 0f, 1)[0], Width, 0f, Speaker), 600f, 400f);

    [Fact]
    public void Speaking_InTheMiddle_GrowsEvenlyOnBothSides()
    {
        AssertSlots(CastRow.Slots(3, Width, Listener), (0f, 300f), (350f, 300f), (700f, 300f));
        AssertSlot(Speaking(3, 1), 300f, 400f);
    }

    [Fact]
    public void Speaking_AtTheRightEdge_GrowsLeftward() =>
        AssertSlot(Speaking(3, 2), 600f, 400f);

    [Fact]
    public void Speaking_AmongMore_GrowsByTheSameRatio() =>
        AssertSlot(Speaking(4, 1), 208.33f, 333.33f);

    [Fact]
    public void Speaking_WithASpeakerShareNoLargerThanTheListeners_DoesNotGrow()
    {
        var slot = new CastSlot(350f, 300f);
        Assert.Equal(slot, CastRow.Speaking(slot, Width, 0.3f, 0.3f));
        Assert.Equal(slot, CastRow.Speaking(slot, Width, 0.3f, 0.2f));
    }

    [Fact]
    public void Speaking_WithoutAListenerShare_IsTheSpeakerShareOfTheWidth() =>
        AssertSlot(CastRow.Speaking(new CastSlot(0f, 0f), Width, 0f, Speaker), 0f, 400f);
}
