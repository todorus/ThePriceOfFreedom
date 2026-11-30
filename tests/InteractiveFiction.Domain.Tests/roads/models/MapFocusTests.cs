using InteractiveFiction.Locations.Models;
using InteractiveFiction.Roads.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.roads.models;

public sealed class MapFocusTests
{
    private static readonly LocationId Garage = At("garage");
    private static readonly LocationId Garden = At("high_garden");
    private static readonly LocationId Labs = At("bravo_labs");
    private static readonly LocationId Tower = At("kinashi_tower");
    private static readonly LocationId OldPlace = At("old_place");

    private static readonly LocationId[] All = [Garage, Garden, Labs, Tower, OldPlace];

    // In story order: the tower is offered first, with a conversation and a mission; then the labs; then the tower again.
    private static readonly MapOption TalkTower = MapOption.Conversation(0, Tower, "Talk to the Heiress");
    private static readonly MapOption TalkLabs = MapOption.Conversation(1, Labs, "Hear the Shepard out");
    private static readonly MapOption Deliver = MapOption.Mission(3, Tower, OldPlace, "Deliver kill orders");

    private static MapFocus Offered() => MapFocus.Everything.Offer([TalkTower, TalkLabs, Deliver], Garage);

    private static string[] Ids(IEnumerable<LocationId> locations) =>
        locations.Select(id => id.Value).Order(StringComparer.Ordinal).ToArray();

    private static string[] Ids(params LocationId[] locations) => Ids(locations.AsEnumerable());

    [Fact]
    public void Everything_ShowsEveryMarker_AndOffersNothing()
    {
        Assert.All(All, location => Assert.True(MapFocus.Everything.IsShown(location)));
        Assert.False(MapFocus.Everything.IsOpen);
        Assert.Empty(MapFocus.Everything.At(Tower));
    }

    [Fact]
    public void AnOffer_ShowsTheLocationsWithOptions_AndWhereThePlayerIs()
    {
        var focus = Offered();

        Assert.Equal(Ids(Garage, Labs, Tower), Ids(All.Where(focus.IsShown)));
        Assert.Equal(Garage, focus.Origin);
        Assert.True(focus.IsOpen);
    }

    [Fact]
    public void AnOffer_GroupsTheOptionsByLocation_InTheStorysOrder()
    {
        var focus = Offered();

        Assert.Equal([Tower, Labs], focus.Locations);
        Assert.Equal([TalkTower, Deliver], focus.At(Tower));
        Assert.Equal([TalkLabs], focus.At(Labs));
        Assert.Empty(focus.At(Garage));
    }

    [Fact]
    public void AnOffer_PointsAtNothing_SoEveryOptionLooksNormalOnTheMap()
    {
        var focus = Offered();

        Assert.Null(focus.Focused);
        Assert.Null(focus.Pointed);
        Assert.All(focus.Offered, option => Assert.Equal(MapOptionLook.Normal, focus.LookOf(option)));
    }

    [Fact]
    public void AnOffer_ListsEveryOption_GroupedByLocation_AllActive()
    {
        Assert.Equal(
            [
                new MapOptionView(TalkTower, MapOptionLook.Active),
                new MapOptionView(Deliver, MapOptionLook.Active),
                new MapOptionView(TalkLabs, MapOptionLook.Active),
            ],
            Offered().Listed);
    }

    [Fact]
    public void AnOffer_WithoutKnowingWhereThePlayerIs_ShowsOnlyTheLocationsWithOptions()
    {
        var focus = MapFocus.Everything.Offer([TalkLabs], null);

        Assert.Equal([Labs], All.Where(focus.IsShown));
        Assert.Null(focus.Origin);
    }

    [Fact]
    public void StepOption_SelectsTheFirstOption_ForwardsFromNothing_AndTheLast_Backwards()
    {
        Assert.Equal(TalkTower, Offered().StepOption(1).Pointed);
        Assert.Equal(TalkLabs, Offered().StepOption(-1).Pointed);
    }

    [Fact]
    public void StepOption_MovesThroughTheList_AcrossLocations_WrappingAround()
    {
        var focus = Offered().StepOption(1);

        Assert.Equal(Deliver, focus.StepOption(1).Pointed);
        Assert.Equal(TalkLabs, focus.StepOption(2).Pointed);
        Assert.Equal(TalkTower, focus.StepOption(3).Pointed);
        Assert.Equal(TalkLabs, focus.StepOption(-1).Pointed);
        Assert.Equal(Labs, focus.StepOption(-1).Focused);
    }

    [Fact]
    public void ASelectedOption_LooksHoveredOnTheMapAndInTheList_ItsLocationActive()
    {
        var focus = Offered().StepOption(2);

        Assert.Equal(Deliver.Index, focus.Selected);
        Assert.Equal(MapOptionLook.Active, focus.LookOf(TalkTower));
        Assert.Equal(MapOptionLook.Hover, focus.LookOf(Deliver));
        Assert.Equal(MapOptionLook.Normal, focus.LookOf(TalkLabs));
        Assert.Equal(
            [new MapOptionView(TalkTower, MapOptionLook.Active), new MapOptionView(Deliver, MapOptionLook.Hover)],
            focus.ViewsAt(Tower));
        Assert.Equal(
            [
                new MapOptionView(TalkTower, MapOptionLook.Active),
                new MapOptionView(Deliver, MapOptionLook.Hover),
                new MapOptionView(TalkLabs, MapOptionLook.Active),
            ],
            focus.Listed);
    }

    [Fact]
    public void Hover_PointsAtTheOption_AndFocusesItsLocation_AndTheListShowsIt()
    {
        var focus = Offered().Hover(Deliver.Index);

        Assert.Equal(Deliver, focus.Pointed);
        Assert.Equal(Tower, focus.Focused);
        Assert.True(focus.IsFocused(Tower));
        Assert.Equal(MapOptionLook.Hover, focus.LookOf(Deliver));
        Assert.Equal(MapOptionLook.Active, focus.LookOf(TalkTower));
        Assert.Equal(
            [
                new MapOptionView(TalkTower, MapOptionLook.Active),
                new MapOptionView(Deliver, MapOptionLook.Hover),
                new MapOptionView(TalkLabs, MapOptionLook.Active),
            ],
            focus.Listed);
    }

    [Fact]
    public void Hover_DropsTheKeysSelection()
    {
        var focus = Offered().StepOption(1).Hover(TalkLabs.Index);

        Assert.Null(focus.Selected);
        Assert.Equal(TalkLabs, focus.Pointed);
        Assert.Equal(Labs, focus.Focused);
    }

    [Fact]
    public void Hover_IgnoresAnOptionNotOffered()
    {
        var focus = Offered();

        Assert.Same(focus, focus.Hover(2));
    }

    [Fact]
    public void Unhover_ClearsTheHoveredOption_Only()
    {
        var focus = Offered().Hover(Deliver.Index);

        Assert.Null(focus.Unhover(Deliver.Index).Pointed);
        Assert.Equal(Deliver, focus.Unhover(TalkTower.Index).Pointed);
    }

    [Fact]
    public void AStep_StartsFromTheOptionUnderTheMouse()
    {
        var focus = Offered().Hover(Deliver.Index);

        Assert.Equal(TalkLabs, focus.StepOption(1).Pointed);
        Assert.Equal(TalkTower, focus.StepOption(-1).Pointed);
        Assert.Null(focus.StepOption(1).Hovered);
        Assert.Equal(TalkLabs.Index, focus.StepOption(1).Selected);
    }

    [Fact]
    public void Choose_AConversation_ShowsOnlyItsJourney_AndMakesItTheDestination()
    {
        var focus = Offered().StepOption(1).Choose(TalkLabs.Index);

        Assert.Equal(Ids(Garage, Labs), Ids(All.Where(focus.IsShown)));
        Assert.True(focus.IsDestination(Labs));
        Assert.False(focus.IsOpen);
        Assert.Null(focus.Focused);
        Assert.Empty(focus.Listed);
    }

    [Fact]
    public void Choose_AMission_ShowsItsStartAndDestination()
    {
        var focus = Offered().Choose(Deliver.Index);

        Assert.Equal(Ids(OldPlace, Tower), Ids(All.Where(focus.IsShown)));
        Assert.True(focus.IsDestination(OldPlace));
    }

    [Fact]
    public void Choose_IgnoresAnOptionNotOffered()
    {
        var focus = Offered();

        Assert.Same(focus, focus.Choose(2));
        Assert.Same(MapFocus.Everything, MapFocus.Everything.Choose(0));
    }

    [Fact]
    public void AfterAChoice_NothingCanBeFocusedOrHovered_UntilTheNextOffer()
    {
        var focus = Offered().Choose(TalkLabs.Index);

        Assert.Null(focus.StepOption(1).Focused);
        Assert.Null(focus.Hover(TalkTower.Index).Pointed);
        Assert.Empty(focus.Listed);
    }

    [Fact]
    public void Withdraw_ClosesTheOffer_AndKeepsWhatIsShown_AndTheDestination()
    {
        var chosen = Offered().Choose(TalkLabs.Index);

        var focus = chosen.Withdraw();

        Assert.False(focus.IsOpen);
        Assert.Equal(Ids(All.Where(chosen.IsShown)), Ids(All.Where(focus.IsShown)));
        Assert.True(focus.IsDestination(Labs));
        Assert.Empty(focus.Listed);
        Assert.Null(Offered().StepOption(1).Withdraw().Focused);
        Assert.Empty(Offered().StepOption(1).Withdraw().Listed);
    }

    [Fact]
    public void ANewOffer_ReplacesTheOneBefore_AndForgetsTheDestination()
    {
        var focus = Offered().Choose(TalkLabs.Index).Offer([Deliver], Labs);

        Assert.Equal(Ids(Labs, Tower), Ids(All.Where(focus.IsShown)));
        Assert.False(focus.IsDestination(Labs));
        Assert.Equal([Tower], focus.Locations);
    }
}
