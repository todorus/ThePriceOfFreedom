using InteractiveFiction.Locations.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.locations.models;

public sealed class MapOptionTests
{
    private static readonly MapOption Talk = MapOption.Conversation(0, At("kinashi_tower"), "Talk");
    private static readonly MapOption Deliver = MapOption.Mission(1, At("kinashi_tower"), At("old_place"), "Deliver");

    [Fact]
    public void AConversation_GoesFromWhereThePlayerIs()
    {
        Assert.Equal((At("garage"), At("kinashi_tower")), Talk.Route(At("garage")));
    }

    [Fact]
    public void AConversation_WhereThePlayerIs_OrWithoutKnowingWhere_HasNoJourney()
    {
        Assert.Null(Talk.Route(At("kinashi_tower")));
        Assert.Null(Talk.Route(null));
    }

    [Theory]
    [InlineData("garage")]
    [InlineData("kinashi_tower")]
    [InlineData("old_place")]
    [InlineData(null)]
    public void AMission_GoesFromItsStartToItsDestination_WhereverThePlayerIs(string? player)
    {
        Assert.Equal(
            (At("kinashi_tower"), At("old_place")),
            Deliver.Route(player is null ? null : At(player)));
    }

    [Fact]
    public void ThePlayerArrives_AtTheConversation_OrTheMissionsDestination()
    {
        Assert.Equal(At("kinashi_tower"), Talk.Arrival);
        Assert.Equal(At("old_place"), Deliver.Arrival);
    }
}
