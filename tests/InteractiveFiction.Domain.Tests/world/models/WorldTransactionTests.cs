using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.world.models;

public sealed class WorldTransactionTests
{
    private static readonly WorldTransaction Empty = new(
        new GameWorld(typeof(Location)).Set(Place("tavern")).Set(Place("forge")),
        baseRevision: 2);

    [Fact]
    public void NewTransaction_HasNoChanges()
    {
        Assert.False(Empty.HasChanges);
        Assert.Empty(Empty.Changes);
        Assert.Empty(Empty.Calls);
        Assert.Equal(2, Empty.BaseRevision);
    }

    [Fact]
    public void Set_ChangesTheWorldAndRecordsTheLatestValueOncePerInstance()
    {
        var transaction = Empty
            .Set(new Location(At("forge"), "Anvil"))
            .Set(new Location(At("tavern"), "Goat"))
            .Set(new Location(At("forge"), "Hammer"));

        Assert.Equal("Hammer", transaction.World.Get<Location>("forge").Name);
        Assert.Equal([new Location(At("forge"), "Hammer"), new Location(At("tavern"), "Goat")], transaction.Changes);
        Assert.False(Empty.HasChanges);
    }

    [Fact]
    public void AdvanceTime_IsAChangeCountedAsTheNetAdvance()
    {
        var transaction = Empty.AdvanceTime(3).AdvanceTime(-1);

        Assert.True(transaction.HasChanges);
        Assert.Equal(2, transaction.TimeAdvance);
        Assert.Equal(2u, transaction.World.Now);
        Assert.Equal(0u, transaction.BaseNow);
        Assert.False(Empty.AdvanceTime(2).AdvanceTime(-2).HasChanges);
    }

    [Fact]
    public void AdvanceTime_BeforeZero_CountsOnlyHowFarTimeActuallyMoved()
    {
        var transaction = new WorldTransaction(Empty.World.AdvanceTime(1), 0).AdvanceTime(-5).AdvanceTime(3);

        Assert.Equal(3u, transaction.World.Now);
        Assert.Equal(2, transaction.TimeAdvance);
    }

    [Fact]
    public void Record_AddsACall()
    {
        Assert.Equal(["a()", "b()"], Empty.Record("a()").Record("b()").Calls);
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new WorldTransaction(null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldTransaction(Empty.World, -1));
        Assert.Throws<ArgumentNullException>(() => Empty.Set(null!));
        Assert.Throws<UnsupportedWorldTypeException>(() => Empty.Set(Character("smith")));
    }
}
