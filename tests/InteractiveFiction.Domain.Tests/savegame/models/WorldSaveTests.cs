using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.SaveGames.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.savegame.models;

public sealed class WorldSaveTests
{
    private static readonly GameWorld Start = WorldOf(
            Day("morning", "evening"),
            Places("garage", "tavern"),
            Resident("courier", "garage") with { Inventory = Stock(("gold", 5)) },
            Resident("claire", "tavern"))
        .WithItemTypes("gold")
        .WithPlayer("courier");

    [Fact]
    public void AWorldWrittenAndReadBack_LoadsOntoTheStartAsItWas()
    {
        var played = Start
            .Set(Start.Get<Character>("courier").MoveTo(At("tavern"), 1) with { Inventory = Stock(("gold", 2)) })
            .Set(Start.Get<Character>("claire").MoveTo(null, 1))
            .AdvanceTime(3);
        var save = new SaveGame(new SuspendedStory("story", 7, "{}"), WorldSave.Save(played));
        var read = Assert.IsType<SaveGameRead.Loaded>(SaveGameFormat.Read(SaveGameFormat.Write(save))).Save;

        var loaded = WorldSave.Load(new WorldTransaction(Start, 9), read.World);

        Assert.Empty(loaded.Warnings);
        Assert.Equal(played, loaded.Transaction.World);
        Assert.Equal(3, loaded.Transaction.TimeAdvance);
        Assert.Equal(9, loaded.Transaction.BaseRevision);
    }

    [Fact]
    public void Load_ASaveWithoutASection_LeavesThatFeatureAsItStarts()
    {
        var sections = WorldSave.Save(Start.AdvanceTime(2)).Remove("time");

        var loaded = WorldSave.Load(new WorldTransaction(Start, 0), sections);

        Assert.Empty(loaded.Warnings);
        Assert.Equal(0u, loaded.Transaction.World.Now);
    }

    [Fact]
    public void Load_ASectionNothingReads_IsSkippedWithAWarning()
    {
        var sections = ImmutableDictionary<string, JsonObject>.Empty.Add("weather", new JsonObject());

        var loaded = WorldSave.Load(new WorldTransaction(Start, 0), sections);

        Assert.Contains("weather", Assert.Single(loaded.Warnings));
        Assert.False(loaded.Transaction.HasChanges);
    }

    [Fact]
    public void All_NameEverySectionOnce() =>
        Assert.Equal(WorldSave.All.Count, WorldSave.All.Select(integration => integration.Name).Distinct().Count());
}
