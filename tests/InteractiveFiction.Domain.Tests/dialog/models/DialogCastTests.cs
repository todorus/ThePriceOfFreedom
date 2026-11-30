using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class DialogCastTests
{
    private static readonly CharacterId Claire = new("claire");
    private static readonly CharacterId Dray = new("dray");
    private static readonly CharacterId Ines = new("ines");

    /// <summary>A world holding Claire, Dray and Ines with these orders.</summary>
    private static GameWorld Stage(int claire = 0, int dray = 0, int ines = 0) =>
        new GameWorld(typeof(Character))
            .Set(Character("claire") with { Order = claire })
            .Set(Character("dray") with { Order = dray })
            .Set(Character("ines") with { Order = ines });

    [Fact]
    public void Arranged_WithTheSameOrder_IsTheOrderTheyJoined()
    {
        var cast = DialogCast.Empty.Speak(Dray).Speak(Claire).Enter(Ines);

        Assert.Equal([Dray, Claire, Ines], cast.Arranged(Stage()));
    }

    [Fact]
    public void Arranged_IsByOrder_LowestOnTheLeft()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Speak(Ines);

        Assert.Equal([Ines, Claire, Dray], cast.Arranged(Stage(claire: 2, dray: 5, ines: -1)));
    }

    [Fact]
    public void Arranged_InsertsANewcomer_AtTheirPlaceInTheOrder()
    {
        var world = Stage(claire: 1, dray: 3, ines: 2);
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);
        Assert.Equal([Claire, Dray], cast.Arranged(world));

        Assert.Equal([Claire, Ines, Dray], cast.Speak(Ines).Arranged(world));
    }

    [Fact]
    public void Arranged_PinsNegativeOrdersLeft_AndPositiveOrdersRight_OfTheRest()
    {
        var world = Stage(claire: 1, dray: 0, ines: -1);
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Speak(Ines);

        Assert.Equal([Ines, Dray, Claire], cast.Arranged(world));
    }

    [Fact]
    public void Arranged_ACharacterWhoComesBack_TakesTheirPlaceInTheOrder_AmongEqualsAtTheEnd()
    {
        var world = Stage(claire: -1);
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Speak(Ines).Exit(Claire).Exit(Dray);

        Assert.Equal([Claire, Ines, Dray], cast.Speak(Dray).Speak(Claire).Arranged(world));
    }

    [Fact]
    public void Arranged_AMemberTheWorldDoesNotHold_HasOrderZero()
    {
        var stranger = new CharacterId("stranger");
        var world = Stage(claire: 1, dray: -1);
        var cast = DialogCast.Empty.Speak(Claire).Speak(stranger).Speak(Dray);

        Assert.Equal([Dray, stranger, Claire], cast.Arranged(world));
    }

    [Fact]
    public void Arranged_KeepsTheMembers_AsTheyJoined()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        cast.Arranged(Stage(claire: 1));

        Assert.Equal([Claire, Dray], cast.Members);
    }

    [Fact]
    public void Arranged_InAWorldWithoutCharacters_Throws()
    {
        var cast = DialogCast.Empty.Speak(Claire);

        Assert.Throws<UnsupportedWorldTypeException>(() => cast.Arranged(new GameWorld(typeof(Location))));
    }

    [Fact]
    public void Empty_HasNobody()
    {
        Assert.Empty(DialogCast.Empty.Members);
        Assert.Null(DialogCast.Empty.Speaker);
    }

    [Fact]
    public void Speak_AddsANewSpeaker_InTheOrderTheySpeak()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        Assert.Equal([Claire, Dray], cast.Members);
        Assert.Equal(Dray, cast.Speaker);
    }

    [Fact]
    public void Speak_KeepsAMember_InTheirPlace()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Speak(Claire);

        Assert.Equal([Claire, Dray], cast.Members);
        Assert.Equal(Claire, cast.Speaker);
    }

    [Fact]
    public void Speak_Narration_KeepsTheMembers_WithNoSpeaker()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(null);

        Assert.Equal([Claire], cast.Members);
        Assert.Null(cast.Speaker);
    }

    [Fact]
    public void IsVibrant_OnlyTheSpeaker_WhileSomeoneSpeaks()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        Assert.True(cast.IsVibrant(Dray));
        Assert.False(cast.IsVibrant(Claire));
    }

    [Fact]
    public void IsVibrant_Everyone_DuringNarration()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Speak(null);

        Assert.True(cast.IsVibrant(Claire));
        Assert.True(cast.IsVibrant(Dray));
    }

    [Fact]
    public void Equals_ComparesMembersAndSpeaker()
    {
        Assert.Equal(DialogCast.Empty.Speak(Claire), DialogCast.Empty.Speak(Claire));
        Assert.NotEqual(DialogCast.Empty.Speak(Claire), DialogCast.Empty.Speak(Claire).Speak(null));
        Assert.NotEqual(DialogCast.Empty.Speak(Claire).Speak(Dray), DialogCast.Empty.Speak(Dray).Speak(Dray));
    }

    private sealed record Unrelated : InteractiveFiction.Story.Models.IStoryDirection;

    [Fact]
    public void Exit_RemovesTheMember_AndTheSpeakerIfItWasThem()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        Assert.Equal(new DialogCast([Dray], Dray), cast.Exit(Claire));
        Assert.Equal(new DialogCast([Claire], null), cast.Exit(Dray));
    }

    [Fact]
    public void Exit_OfSomeoneNotInTheCast_ChangesNothing()
    {
        var cast = DialogCast.Empty.Speak(Claire);

        Assert.Same(cast, cast.Exit(Dray));
    }

    [Fact]
    public void Speak_AfterExit_RejoinsAtTheEnd()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray).Exit(Claire).Speak(Claire);

        Assert.Equal([Dray, Claire], cast.Members);
        Assert.Equal(Claire, cast.Speaker);
    }

    [Fact]
    public void Direct_ClearStage_EmptiesTheCast_AndExitStage_RemovesOne()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        Assert.Equal(DialogCast.Empty, cast.Direct(new ClearStage()));
        Assert.Equal([Dray], cast.Direct(new ExitStage(Claire)).Members);
    }

    [Fact]
    public void Enter_AddsTheMemberAtTheEnd_WithoutMakingThemSpeak()
    {
        var cast = DialogCast.Empty.Speak(Claire).Enter(Dray);

        Assert.Equal(new DialogCast([Claire, Dray], Claire), cast);
        Assert.Equal(cast, cast.Direct(new EnterStage(Dray)));
    }

    [Fact]
    public void Enter_OfSomeoneInTheCast_ChangesNothing()
    {
        var cast = DialogCast.Empty.Speak(Claire).Speak(Dray);

        Assert.Same(cast, cast.Enter(Claire));
    }

    [Fact]
    public void Direct_ThatIsNotAboutTheStage_ChangesNothing()
    {
        var cast = DialogCast.Empty.Speak(Claire);

        Assert.Same(cast, cast.Direct(new Unrelated()));
    }
}
