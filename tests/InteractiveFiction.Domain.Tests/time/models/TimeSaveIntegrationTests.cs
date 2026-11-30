using System.Text.Json.Nodes;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.time.models;

public sealed class TimeSaveIntegrationTests
{
    private static readonly TimeSaveIntegration Integration = new();

    private static readonly GameWorld Start = WorldOf(Day("morning", "evening"), Places("garage"));

    [Fact]
    public void SaveAndLoad_PutTheTimeBack()
    {
        var section = Integration.Save(Start.AdvanceTime(5));

        var loaded = Integration.Load(new WorldTransaction(Start, 0), section);

        Assert.Equal("""{"now":5}""", section.ToJsonString());
        Assert.Empty(loaded.Warnings);
        Assert.Equal(5u, loaded.Transaction.World.Now);
        Assert.Equal(5, loaded.Transaction.TimeAdvance);
    }

    [Fact]
    public void Load_ATimeItCannotRead_LeavesTimeAsItStarts()
    {
        var loaded = Integration.Load(new WorldTransaction(Start, 0), JsonNode.Parse("""{"now":-1}""")!.AsObject());

        Assert.Single(loaded.Warnings);
        Assert.Equal(0u, loaded.Transaction.World.Now);
    }
}
