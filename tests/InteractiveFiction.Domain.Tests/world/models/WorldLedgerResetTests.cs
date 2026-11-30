using InteractiveFiction.Characters.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.world.models;

public sealed class WorldLedgerResetTests
{
    private static readonly GameWorld Start = WorldOf(Day("morning"), Places("garage", "tavern"), Resident("courier", "garage"));

    [Fact]
    public void Reset_PutsTheWorldBack_AsTheNextRevision()
    {
        var moved = Start.Get<Character>("courier").MoveTo(At("tavern"), 0);
        var changed = new WorldLedger(Start).Apply([moved], 0, 3).Ledger;

        var reset = changed.Reset(Start);

        Assert.Equal(Start, reset.World);
        Assert.Equal(0u, reset.World.Now);
        Assert.Equal(changed.Revision + 1, reset.Revision);
    }

    [Fact]
    public void Reset_ForgetsWhatChangedBefore_SoALaterChangeIsNoConflict()
    {
        var moved = Start.Get<Character>("courier").MoveTo(At("tavern"), 0);
        var changed = new WorldLedger(Start).Apply([moved], 0).Ledger;
        var reset = changed.Reset(Start);

        var commit = reset.Apply([moved], reset.Revision);

        Assert.Empty(commit.Conflicts);
    }

    [Fact]
    public void Reset_WithoutAWorld_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new WorldLedger(Start).Reset(null!));
}
