using System.Text.Json.Nodes;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.characters.models;

public sealed class CharacterSaveIntegrationTests
{
    private static readonly CharacterSaveIntegration Integration = new();

    private static readonly GameWorld Start = WorldOf(
        Day("morning"),
        Places("garage", "tavern"),
        Resident("courier", "garage"),
        Resident("claire", "tavern")).WithPlayer("courier");

    private static WorldTransaction Fresh() => new(Start, 4);

    [Fact]
    public void Save_KeepsWhereEveryoneIsAndWhenTheyWereMoved()
    {
        var world = Start
            .Set(Start.Get<Character>("courier").MoveTo(At("tavern"), 2))
            .Set(Start.Get<Character>("claire").MoveTo(null, 3));

        var section = Integration.Save(world);

        Assert.Equal(
            """{"courier":{"location":"tavern","movedAt":2},"claire":{"location":null,"movedAt":3}}""",
            section.ToJsonString());
    }

    [Fact]
    public void Load_PutsBackWhereEveryoneWas_OverTheWorldAsItStarts()
    {
        var saved = Start.Set(Start.Get<Character>("courier").MoveTo(At("tavern"), 2));

        var loaded = Integration.Load(Fresh(), Integration.Save(saved));

        Assert.Empty(loaded.Warnings);
        var courier = loaded.Transaction.World.Get<Character>("courier");
        Assert.Equal((At("tavern"), (uint?)2), (courier.Location, courier.MovedAt));
        Assert.Equal("Courier", courier.Name);
        Assert.Equal(["courier"], loaded.Transaction.Changes.Select(change => change.Id));
    }

    [Fact]
    public void Load_SkipsCharactersAndLocationsTheWorldNoLongerHolds()
    {
        var section = JsonNode.Parse(
            """{"ghost":{"location":"garage","movedAt":null},"claire":{"location":"moon","movedAt":1}}""")!.AsObject();

        var loaded = Integration.Load(Fresh(), section);

        Assert.Equal(2, loaded.Warnings.Count);
        Assert.False(loaded.Transaction.HasChanges);
    }

    [Fact]
    public void Load_SkipsAnEntryItCannotRead()
    {
        var section = JsonNode.Parse("""{"claire":{"location":3,"movedAt":"soon"}}""")!.AsObject();

        var loaded = Integration.Load(Fresh(), section);

        Assert.Single(loaded.Warnings);
        Assert.Equal(At("tavern"), loaded.Transaction.World.Get<Character>("claire").Location);
    }
}
