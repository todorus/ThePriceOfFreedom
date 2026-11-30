using InteractiveFiction.Characters.Models;
using InteractiveFiction.Dialog.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.dialog.models;

public sealed class DialogSessionTests
{
    private static readonly DialogSession Session = DialogSession.Empty.Adopt("story");

    [Fact]
    public void Adopt_ShowsTheFirstStoryOnly()
    {
        var session = DialogSession.Empty.Adopt("first").Adopt("second");

        Assert.True(session.Shows("first"));
        Assert.False(session.Shows("second"));
    }

    [Fact]
    public void Shows_NothingBeforeAStoryIsAdopted()
    {
        Assert.False(DialogSession.Empty.Shows("story"));
    }

    [Fact]
    public void OnLineRevealed_ContinuesTheTurnOfALineThatCanContinue_Once()
    {
        var (session, turn) = Session.OnLine(3, canContinue: true).OnLineRevealed(3);
        var (_, again) = session.OnLineRevealed(3);

        Assert.Equal(3, turn);
        Assert.Null(again);
    }

    [Fact]
    public void OnLineRevealed_DoesNotContinueALineThatCannot()
    {
        var (_, turn) = Session.OnLine(3, canContinue: false).OnLineRevealed(3);

        Assert.Null(turn);
    }

    [Fact]
    public void OnLineRevealed_IgnoresAnOlderLine()
    {
        var (session, turn) = Session.OnLine(4, canContinue: true).OnLineRevealed(3);

        Assert.Null(turn);
        Assert.Equal(4, session.RevealTurn);
    }

    [Fact]
    public void OnLineRevealed_DoesNotContinue_WhenChoicesFollowedTheLine()
    {
        var (_, turn) = Session.OnLine(3, canContinue: true).OnChoices(3, [0, 1]).OnLineRevealed(3);

        Assert.Null(turn);
    }

    [Fact]
    public void OnChoicePicked_GivesTheStorysIndexOfThePressedChoice()
    {
        var (_, index) = Session.OnChoices(5, [2, 4, 7]).OnChoicePicked(5, 1);

        Assert.Equal(4, index);
    }

    [Fact]
    public void OnChoicePicked_AnswersOnce()
    {
        var (session, _) = Session.OnChoices(5, [0, 1]).OnChoicePicked(5, 0);
        var (_, again) = session.OnChoicePicked(5, 1);

        Assert.Null(again);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, -1)]
    [InlineData(5, 2)]
    public void OnChoicePicked_IgnoresOtherTurnsAndPositions(int turn, int position)
    {
        var (session, index) = Session.OnChoices(5, [0, 1]).OnChoicePicked(turn, position);

        Assert.Null(index);
        Assert.Equal(5, session.ChoiceTurn);
    }

    [Fact]
    public void OnChoicePicked_IgnoresChoicesReplacedByALaterLine()
    {
        var (_, index) = Session.OnChoices(5, [0, 1]).OnLine(6, canContinue: true).OnChoicePicked(5, 0);

        Assert.Null(index);
    }

    [Fact]
    public void OnFinished_AnswersNothingMore()
    {
        var finished = Session.OnLine(3, canContinue: true).OnChoices(3, [0]).OnFinished();

        Assert.Null(finished.OnLineRevealed(3).ContinueTurn);
        Assert.Null(finished.OnChoicePicked(3, 0).ChoiceIndex);
        Assert.Null(finished.OnLine(4, canContinue: true).OnLineRevealed(4).ContinueTurn);
        Assert.Null(finished.OnChoices(4, [0]).OnChoicePicked(4, 0).ChoiceIndex);
    }
    private static readonly MapChoiceOption[] Offered =
        [MapChoiceOption.Of(0, Conversation("garage")), MapChoiceOption.Of(2, Conversation("high_garden"))];

    [Fact]
    public void Mode_IsNone_UntilSomethingIsShown()
    {
        Assert.Equal(DialogMode.None, Session.Mode);
    }

    [Fact]
    public void OnLine_UsesTheDialog()
    {
        Assert.Equal(DialogMode.Dialog, Session.OnLine(1, canContinue: true).Mode);
    }

    [Fact]
    public void OnMapOptions_StaysInTheDialog_UntilHandedOff()
    {
        var session = Session.OnLine(3, canContinue: false).OnMapOptions(3, [.. Offered]);

        Assert.Equal(DialogMode.Dialog, session.Mode);
        Assert.Equal(3, session.HandOffTurn);
    }

    [Fact]
    public void OnHandedOff_OffersTheOptionsOnTheMap_Once()
    {
        var (session, options) = Session.OnLine(3, canContinue: false).OnMapOptions(3, [.. Offered]).OnHandedOff(3);
        var (_, again) = session.OnHandedOff(3);

        Assert.Equal(Offered, options);
        Assert.Equal(DialogMode.Map, session.Mode);
        Assert.Null(again);
    }

    [Fact]
    public void OnHandedOff_IgnoresAnotherTurn()
    {
        var (session, options) = Session.OnMapOptions(3, [.. Offered]).OnHandedOff(2);

        Assert.Null(options);
        Assert.Equal(3, session.HandOffTurn);
    }

    [Fact]
    public void OnMapOptionChosen_GivesTheOptionWithThatIndex_Once()
    {
        var (offered, _) = Session.OnMapOptions(3, [.. Offered]).OnHandedOff(3);

        var (session, chosen) = offered.OnMapOptionChosen(3, 2);
        var (_, again) = session.OnMapOptionChosen(3, 2);

        Assert.Equal(Offered[1], chosen);
        Assert.Null(again);
    }

    [Fact]
    public void OnMapOptionChosen_GivesAMissionWithItsChoice()
    {
        var (offered, _) = Session
            .OnMapOptions(3, [MapChoiceOption.Of(1, Mission("garage", "high_garden"))])
            .OnHandedOff(3);

        var (_, chosen) = offered.OnMapOptionChosen(3, 1);

        Assert.Equal(MapChoiceOption.Of(1, Mission("garage", "high_garden")), chosen);
    }

    [Fact]
    public void OnMapOptionChosen_IgnoresAnotherTurn_OrAnIndexNotOffered()
    {
        var (offered, _) = Session.OnMapOptions(3, [.. Offered]).OnHandedOff(3);

        Assert.Null(offered.OnMapOptionChosen(2, 2).Chosen);
        Assert.Null(offered.OnMapOptionChosen(3, 1).Chosen);
    }

    [Fact]
    public void OnMapOptionChosen_IgnoresOptionsNotYetHandedOff()
    {
        var waiting = Session.OnMapOptions(3, [.. Offered]);

        Assert.Null(waiting.OnMapOptionChosen(3, 2).Chosen);
    }

    [Fact]
    public void OnLine_ReturnsToTheDialog_AndDropsTheMapOptions()
    {
        var (offered, _) = Session.OnMapOptions(3, [.. Offered]).OnHandedOff(3);

        var session = offered.OnLine(4, canContinue: true);

        Assert.Equal(DialogMode.Dialog, session.Mode);
        Assert.Null(session.OnMapOptionChosen(3, 2).Chosen);
    }

    [Fact]
    public void OnFinished_ShowsTheDialog_AndAnswersNoMapOption()
    {
        var (offered, _) = Session.OnMapOptions(3, [.. Offered]).OnHandedOff(3);

        var finished = offered.OnFinished();

        Assert.Equal(DialogMode.Dialog, finished.Mode);
        Assert.Null(finished.OnMapOptionChosen(3, 2).Chosen);
        Assert.Null(finished.OnMapOptions(4, [.. Offered]).OnHandedOff(4).Options);
    }

    private static readonly CharacterId Claire = new("claire");
    private static readonly CharacterId Dray = new("dray");

    [Fact]
    public void Cast_IsEmpty_BeforeAnyoneSpeaks()
    {
        Assert.Equal(DialogCast.Empty, Session.OnLine(1, canContinue: true).Cast);
    }

    [Fact]
    public void OnLine_AddsTheSpeakerToTheCast_AndNarrationKeepsIt()
    {
        var session = Session
            .OnLine(1, canContinue: true, Claire)
            .OnLine(2, canContinue: true, Dray)
            .OnLine(3, canContinue: true);

        Assert.Equal([Claire, Dray], session.Cast.Members);
        Assert.Null(session.Cast.Speaker);
    }

    [Fact]
    public void Cast_StaysWhileChoicesAreShown()
    {
        var session = Session.OnLine(1, canContinue: false, Claire).OnChoices(1, [0, 1]);

        Assert.Equal(DialogCast.Empty.Speak(Claire), session.Cast);
    }

    [Fact]
    public void OnHandedOff_ClearsTheStage_BeforeTheJourney()
    {
        var (onMap, _) = Session
            .OnLine(3, canContinue: false, Claire)
            .OnDirections([new EnterStage(Dray)])
            .OnLine(3, canContinue: false)
            .OnMapOptions(3, [.. Offered])
            .OnHandedOff(3);

        Assert.Equal(DialogCast.Empty, onMap.Cast);
    }

    [Fact]
    public void OnHandedOff_OfAnotherTurn_KeepsTheStage()
    {
        var waiting = Session.OnLine(3, canContinue: false, Claire).OnMapOptions(3, [.. Offered]);

        var (session, _) = waiting.OnHandedOff(2);

        Assert.Equal(DialogCast.Empty.Speak(Claire), session.Cast);
    }

    [Fact]
    public void OnHandedOff_KeepsTheDirections_ForTheDialogueAfterTheMap()
    {
        var (onMap, _) = Session
            .OnLine(3, canContinue: false, Claire)
            .OnDirections([new EnterStage(Dray)])
            .OnMapOptions(3, [.. Offered])
            .OnHandedOff(3);
        var (picked, _) = onMap.OnMapOptionChosen(3, 2);

        Assert.Equal(DialogCast.Empty, onMap.Cast);
        Assert.Single(onMap.Directions);
        Assert.Equal(new DialogCast([Dray], null), picked.OnLine(4, canContinue: true).Cast);
    }

    [Fact]
    public void Cast_StartsEmpty_InTheDialogueAfterTheMap()
    {
        var (onMap, _) = Session
            .OnLine(3, canContinue: false, Claire)
            .OnMapOptions(3, [.. Offered])
            .OnHandedOff(3);
        var (picked, _) = onMap.OnMapOptionChosen(3, 2);

        var next = picked.OnLine(4, canContinue: true, Dray);

        Assert.Equal(DialogCast.Empty, onMap.Cast);
        Assert.Equal([Dray], next.Cast.Members);
    }

    [Fact]
    public void Cast_StartsEmpty_WhenChoicesFollowTheMap()
    {
        var (onMap, _) = Session
            .OnLine(3, canContinue: false, Claire)
            .OnMapOptions(3, [.. Offered])
            .OnHandedOff(3);

        Assert.Equal(DialogCast.Empty, onMap.OnChoices(4, [0]).Cast);
    }

    [Fact]
    public void Cast_DoesNotChange_OnceFinished()
    {
        var finished = Session.OnLine(1, canContinue: false, Claire).OnFinished();

        Assert.Equal(DialogCast.Empty.Speak(Claire), finished.Cast);
        Assert.Equal(DialogCast.Empty.Speak(Claire), finished.OnLine(2, canContinue: true, Dray).Cast);
    }

    [Fact]
    public void OnDirections_WaitForTheNextLine_ThenChangeTheCastInOrder()
    {
        var shown = Session.OnLine(1, canContinue: true, Claire).OnLine(2, canContinue: true, Dray);

        var directed = shown.OnDirections([new ExitStage(Claire), new ClearStage(), new EnterStage(Claire)]);
        var next = directed.OnLine(3, canContinue: true);

        Assert.Equal(shown.Cast, directed.Cast);
        Assert.Equal(3, directed.Directions.Count);
        Assert.Equal(new DialogCast([Claire], null), next.Cast);
        Assert.Empty(next.Directions);
    }

    [Fact]
    public void OnDirections_AreAppliedBeforeTheLinesSpeakerJoins()
    {
        var next = Session
            .OnLine(1, canContinue: true, Claire)
            .OnDirections([new ExitStage(Claire), new EnterStage(Dray)])
            .OnLine(2, canContinue: true, Claire);

        Assert.Equal(new DialogCast([Dray, Claire], Claire), next.Cast);
    }

    [Fact]
    public void OnDirections_ChangeTheCast_WithChoicesAndTheEnd()
    {
        var shown = Session.OnLine(1, canContinue: false, Claire);

        Assert.Equal(DialogCast.Empty, shown.OnDirections([new ClearStage()]).OnChoices(1, [0]).Cast);
        Assert.Equal(DialogCast.Empty, shown.OnDirections([new ExitStage(Claire)]).OnFinished().Cast);
    }

    [Fact]
    public void EnterStage_BeforeTheFirstLineAfterTheMap_StaysInTheNewDialogue()
    {
        var (onMap, _) = Session
            .OnLine(3, canContinue: false, Claire)
            .OnMapOptions(3, [.. Offered])
            .OnHandedOff(3);
        var (picked, _) = onMap.OnMapOptionChosen(3, 2);

        var next = picked.OnDirections([new EnterStage(Dray)]).OnLine(4, canContinue: true);

        Assert.Equal(new DialogCast([Dray], null), next.Cast);
    }

    [Fact]
    public void OnDirections_AreIgnored_OnceFinished()
    {
        var finished = Session.OnLine(1, canContinue: false, Claire).OnFinished();

        Assert.Same(finished, finished.OnDirections([new ClearStage()]));
    }

    [Fact]
    public void OnScreenFinished_ContinuesAScreenThatCanContinue_Once()
    {
        var shown = Session.OnScreen(2, canContinue: true);
        var (finished, turn) = shown.OnScreenFinished(2);
        var (_, again) = finished.OnScreenFinished(2);

        Assert.True(shown.IsOnScreen);
        Assert.Equal(2, turn);
        Assert.False(finished.IsOnScreen);
        Assert.Null(again);
    }

    [Fact]
    public void OnScreenFinished_DoesNotContinue_AScreenFollowedByChoices()
    {
        var (finished, turn) = Session.OnScreen(2, canContinue: false).OnScreenFinished(2);

        Assert.Null(turn);
        Assert.False(finished.IsOnScreen);
    }

    [Fact]
    public void OnScreenFinished_OfAnotherTurn_ChangesNothing()
    {
        var shown = Session.OnScreen(5, canContinue: true);
        var (session, turn) = shown.OnScreenFinished(4);

        Assert.Null(turn);
        Assert.Same(shown, session);
    }

    [Fact]
    public void OnScreen_IsNotRevealedByTheView()
    {
        var (_, turn) = Session.OnScreen(3, canContinue: true).OnLineRevealed(3);

        Assert.Null(turn);
    }

    [Fact]
    public void OnScreen_ClearsTheStage_KeepsItsDirections()
    {
        var spoken = Session.OnLine(1, canContinue: true, Claire).OnDirections([new ClearStage()]);
        var shown = spoken.OnScreen(2, canContinue: true);

        Assert.Equal(DialogCast.Empty, shown.Cast);
        Assert.Equal(spoken.Directions, shown.Directions);
    }

    [Fact]
    public void OnScreen_SpeakerAfterTheScreen_JoinsAnEmptyStage()
    {
        var shown = Session.OnLine(1, canContinue: true, Claire).OnScreen(2, canContinue: true);
        var (finished, _) = shown.OnScreenFinished(2);

        Assert.Equal(new DialogCast([Dray], Dray), finished.OnLine(3, canContinue: true, Dray).Cast);
    }

    [Fact]
    public void OnScreen_DirectionsBeforeTheScreen_ApplyAfterIt()
    {
        var shown = Session
            .OnLine(1, canContinue: true, Claire)
            .OnDirections([new EnterStage(Dray)])
            .OnScreen(2, canContinue: true);
        var (finished, _) = shown.OnScreenFinished(2);

        Assert.Equal(new DialogCast([Dray], null), finished.OnLine(3, canContinue: true).Cast);
    }

    [Fact]
    public void OnScreen_ChangesNothing_OnceFinished()
    {
        var finished = Session.OnLine(1, canContinue: false, Claire).OnFinished();

        Assert.Equal(DialogCast.Empty.Speak(Claire), finished.OnScreen(2, canContinue: false).Cast);
    }

    [Fact]
    public void OnScreen_InTheDialog_StepsAside()
    {
        var shown = Session.OnLine(1, canContinue: true, Claire).OnScreen(2, canContinue: true);
        var (finished, _) = shown.OnScreenFinished(2);

        Assert.Equal(DialogMode.Screen, shown.Mode);
        Assert.Equal(DialogMode.Screen, finished.Mode);
    }

    [Fact]
    public void OnScreen_MapOptionsAfterIt_GoStraightToTheMap()
    {
        var shown = Session.OnLine(1, canContinue: true, Claire).OnScreen(2, canContinue: false);
        var (finished, _) = shown.OnScreenFinished(2);

        var offered = finished.OnMapOptions(2, [.. Offered]);
        var (onMap, options) = offered.OnHandedOff(2);

        Assert.Equal(DialogMode.Screen, offered.Mode);
        Assert.Equal(DialogMode.Map, onMap.Mode);
        Assert.Equal(Offered, options);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("choices")]
    [InlineData("end")]
    public void OnScreen_WhatTheStoryShowsAfterIt_BringsTheDialogBack(string shows)
    {
        var shown = Session.OnLine(1, canContinue: false, Claire).OnScreen(2, canContinue: false);
        var (finished, _) = shown.OnScreenFinished(2);

        var next = shows switch
        {
            "line" => finished.OnLine(3, canContinue: true),
            "choices" => finished.OnChoices(2, [0]),
            _ => finished.OnFinished(),
        };

        Assert.Equal(DialogMode.Dialog, next.Mode);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("choices")]
    [InlineData("end")]
    public void StartsDialogue_AfterAScreen(string shows)
    {
        var shown = Session.OnLine(1, canContinue: false, Claire).OnScreen(2, canContinue: false);
        var (finished, _) = shown.OnScreenFinished(2);

        var next = shows switch
        {
            "line" => finished.OnLine(3, canContinue: true),
            "choices" => finished.OnChoices(2, [0]),
            _ => finished.OnFinished(),
        };

        Assert.True(next.StartsDialogue(finished));
    }

    [Fact]
    public void StartsDialogue_TheFirstTime()
    {
        Assert.True(Session.OnLine(1, canContinue: true).StartsDialogue(Session));
    }

    [Fact]
    public void StartsDialogue_AfterTheMap()
    {
        var onMap = Session.OnLine(1, canContinue: false, Claire)
            .OnMapOptions(1, [.. Offered])
            .OnHandedOff(1).Session;

        Assert.True(onMap.OnLine(2, canContinue: true).StartsDialogue(onMap));
    }

    [Fact]
    public void StartsDialogue_NotWhileTheDialogIsInUse()
    {
        var talking = Session.OnLine(1, canContinue: true, Claire);

        Assert.False(talking.OnLine(2, canContinue: false).StartsDialogue(talking));
        Assert.False(talking.OnChoices(2, [0]).StartsDialogue(talking));
    }

    [Fact]
    public void StartsDialogue_NotAsTheDialogStepsAside()
    {
        var talking = Session.OnLine(1, canContinue: false, Claire);
        var offered = talking.OnMapOptions(1, [.. Offered]);

        Assert.False(talking.OnScreen(2, canContinue: true).StartsDialogue(talking));
        Assert.False(offered.OnHandedOff(1).Session.StartsDialogue(offered));
    }

    [Fact]
    public void StartsDialogue_MapOptionsAfterAScreen_StartNone_TheLineAfterTheMapDoes()
    {
        var (finished, _) = Session.OnLine(1, canContinue: true, Claire)
            .OnScreen(2, canContinue: false)
            .OnScreenFinished(2);
        var offered = finished.OnMapOptions(2, [.. Offered]);
        var onMap = offered.OnHandedOff(2).Session;

        Assert.False(offered.StartsDialogue(finished));
        Assert.False(onMap.StartsDialogue(offered));
        Assert.True(onMap.OnLine(3, canContinue: true).StartsDialogue(onMap));
    }

    [Fact]
    public void OnScreen_BeforeAnythingIsShown_KeepsNone()
    {
        Assert.Equal(DialogMode.None, Session.OnScreen(1, canContinue: true).Mode);
    }

    [Fact]
    public void OnScreen_InTheMap_StartsNoDialogue_TheNextLineDoes()
    {
        var onMap = Session.OnLine(1, canContinue: false, Claire)
            .OnMapOptions(1, [])
            .OnHandedOff(1).Session;
        var shown = onMap.OnScreen(2, canContinue: true);
        var (finished, _) = shown.OnScreenFinished(2);

        Assert.Equal(DialogMode.Map, shown.Mode);
        Assert.Equal(DialogMode.Dialog, finished.OnLine(3, canContinue: true).Mode);
    }
}
