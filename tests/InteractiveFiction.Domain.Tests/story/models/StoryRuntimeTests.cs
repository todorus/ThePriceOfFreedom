using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

public sealed class StoryRuntimeTests
{
    private static readonly GameWorld World = new GameWorld(typeof(Location)).Set(Place("tavern"));

    /// <summary>Binds <c>name(id)</c> as a query and <c>rename(id, name)</c> as a change of a location.</summary>
    private static StoryRuntime WithLocationFunctions(string source)
    {
        var runtime = Runtime(source);
        runtime.Query<string, string>("name", (world, id) => world.Get<Location>(id).Name);
        runtime.Change<string, string>("rename", (transaction, id, name) =>
            transaction.Set(transaction.World.Get<Location>(id) with { Name = name }));
        return runtime;
    }

    [Fact]
    public void Query_AnswersFromTheWorldOfTheRead()
    {
        var runtime = WithLocationFunctions("""
            EXTERNAL name(id)
            You enter {name("tavern")}.
            """);

        var read = runtime.Read(World, revision: 0);

        Assert.Equal("You enter Tavern.", read.Text);
        Assert.False(read.Transaction.HasChanges);
    }

    [Fact]
    public void Change_IsSeenByLaterCallsInTheSameRead_AndReturnedAsTheTransaction()
    {
        var runtime = WithLocationFunctions("""
            EXTERNAL name(id)
            EXTERNAL rename(id, name)
            ~ rename("tavern", "The Goat")
            Welcome to {name("tavern")}.
            """);

        var read = runtime.Read(World, revision: 3);

        Assert.Equal("Welcome to The Goat.", read.Text);
        Assert.Equal(3, read.Transaction.BaseRevision);
        Assert.Equal([new Location(At("tavern"), "The Goat")], read.Transaction.Changes);
        Assert.Equal(["rename(\"tavern\", \"The Goat\")"], read.Transaction.Calls);
        Assert.Equal("Tavern", World.Get<Location>("tavern").Name);
    }

    [Fact]
    public void Change_IsNeverRunByLookahead_SoEachReadHoldsOnlyItsOwnChanges()
    {
        var runtime = WithLocationFunctions("""
            EXTERNAL name(id)
            EXTERNAL rename(id, name)
            First line.
            ~ rename("tavern", "The Goat")
            Now {name("tavern")}.
            """);

        var first = runtime.Read(World, revision: 0);
        var second = runtime.Read(first.Transaction.World, revision: 0);

        Assert.Equal("First line.", first.Text);
        Assert.False(first.Transaction.HasChanges);
        Assert.Equal("Now The Goat.", second.Text);
        Assert.Equal(["rename(\"tavern\", \"The Goat\")"], second.Transaction.Calls);
    }

    [Fact]
    public void Read_ReturnsTagsAndChoices_AndChooseContinuesTheStory()
    {
        var runtime = Runtime("""
            Pick one. #mood:calm
            * [Left] You go left.
            * [Right #risky] You go right.
            - -> END
            """);

        var read = runtime.Read(World, 0);

        Assert.Equal(["mood:calm"], read.Tags);
        Assert.Equal([new StoryChoice(0, "Left", []), new StoryChoice(1, "Right", ["risky"])], read.Choices);
        Assert.False(runtime.CanContinue);
        Assert.False(runtime.HasEnded);

        runtime.Choose(1);

        Assert.Equal("You go right.", runtime.ReadAll(World).Text());
        Assert.True(runtime.HasEnded);
    }

    [Fact]
    public void Tags_BelongToTheLineTheyEndOrStandAbove_AndATagBelowALineBelongsToTheNext()
    {
        var runtime = Runtime("""
            #bark: above
            SHEPARD: "Above."
            SHEPARD: "End of line." #bark: end
            SHEPARD: "Below."
            #bark: below
            SHEPARD: "After below."
            -> END
            """);

        var reads = runtime.ReadAll(World);

        Assert.Equal(
            [
                "SHEPARD: \"Above.\" | bark: above",
                "SHEPARD: \"End of line.\" | bark: end",
                "SHEPARD: \"Below.\" | ",
                "SHEPARD: \"After below.\" | bark: below",
            ],
            reads.Select(read => $"{read.Text} | {string.Join(", ", read.Tags)}"));
    }

    [Fact]
    public void Tags_AtTheTopOfAKnot_BelongToItsFirstLine()
    {
        var runtime = Runtime("""
            -> lab
            === lab ===
            #bark: mild_surprise
            SHEPARD: "Sit down."
            SHEPARD: "Please."
            -> END
            """);

        var reads = runtime.ReadAll(World);

        Assert.Equal(["bark: mild_surprise"], reads[0].Tags);
        Assert.Empty(reads[1].Tags);
    }

    [Fact]
    public void Tags_CanHoldLogic()
    {
        var runtime = Runtime("""
            VAR mood = "mild_surprise"
            SHEPARD: "I didn't expect you would come." #bark: {mood}
            -> END
            """);

        Assert.Equal(["bark: mild_surprise"], runtime.Read(World, 0).Tags);
    }

    private const string Fork = """
        EXTERNAL name(id)
        VAR visits = 0
        Pick one.
        * [Left]
          ~ visits = visits + 1
          You go left.
        * [Right]
          ~ visits = visits + 2
          You go right.
        - Visits {visits}, at {name("tavern")}.
        -> END
        """;

    [Fact]
    public void RestoreState_GoesOnFromTheChoiceMade_InAnotherRuntime()
    {
        var first = WithLocationFunctions(Fork);
        first.Read(World, 0);
        first.Choose(1);
        var saved = first.SaveState();

        var second = WithLocationFunctions(Fork);
        second.RestoreState(saved);

        Assert.True(second.CanContinue);
        Assert.Equal("You go right.\nVisits 2, at Tavern.", second.ReadAll(World).Text());
        Assert.True(second.HasEnded);
    }

    [Fact]
    public void RestoreState_KeepsTheChoicesOnShow_WhenSavedBeforeChoosing()
    {
        var first = WithLocationFunctions(Fork);
        first.Read(World, 0);
        var saved = first.SaveState();

        var second = WithLocationFunctions(Fork);
        second.RestoreState(saved);

        Assert.False(second.CanContinue);
        Assert.Equal(["Left", "Right"], second.Choices.Select(choice => choice.Text));
    }

    [Fact]
    public void RestoreState_SomethingThatIsNotAState_Throws()
    {
        var runtime = Runtime("Hi.");

        Assert.Throws<StoryLoadException>(() => runtime.RestoreState("{ not a state }"));
    }

    [Fact]
    public void SaveState_DuringARead_FailsTheRead()
    {
        StoryRuntime? runtime = null;
        runtime = Runtime("""
            EXTERNAL save()
            Saved {save()}.
            """);
        runtime.Query("save", _ => runtime.SaveState().Length);

        Assert.Throws<StoryReadException>(() => runtime.Read(World, 0));
    }

    [Fact]
    public void Choose_AnIndexThatIsNotOffered_Throws()
    {
        var runtime = Runtime("* [Only] Done.\n- -> END");
        runtime.Read(World, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => runtime.Choose(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => runtime.Choose(-1));
    }

    [Fact]
    public void MissingBindings_ListsTheCalledFunctionsNothingBound()
    {
        var runtime = Runtime("""
            EXTERNAL name(id)
            EXTERNAL rename(id, name)
            EXTERNAL unused()
            {name("tavern")}
            * [Rename] {rename("tavern", "x")}
            - -> END
            """);

        Assert.Equal(["name", "rename"], runtime.Externals);
        Assert.Equal(["name", "rename"], runtime.MissingBindings);

        runtime.Query<string, string>("name", (world, id) => id);

        Assert.Equal(["rename"], runtime.MissingBindings);
    }

    [Fact]
    public void MissingBindings_FindsCallsInsideInkFunctions()
    {
        var runtime = Runtime("""
            EXTERNAL name(id)
            Hi {greet()}.
            -> END
            === function greet() ===
            ~ return name("tavern")
            """);

        Assert.Equal(["name"], runtime.MissingBindings);
    }

    [Fact]
    public void Bind_TheSameNameTwice_Throws()
    {
        var runtime = Runtime("Hi.");
        runtime.Query("count", _ => 1);

        Assert.Throws<InvalidOperationException>(() => runtime.Query("count", _ => 2));
    }

    [Fact]
    public void Read_AFunctionThatThrows_FailsTheRead()
    {
        var runtime = WithLocationFunctions("""
            EXTERNAL name(id)
            EXTERNAL rename(id, name)
            ~ rename("tavern", "The Goat")
            You enter {name("castle")}.
            """);

        var exception = Assert.Throws<StoryReadException>(() => runtime.Read(World, 0));

        Assert.IsType<UnknownWorldIdException>(exception.InnerException);
        Assert.Equal("test", exception.StoryId);
    }

    [Fact]
    public void Read_AnUnboundFunction_FailsTheRead()
    {
        var runtime = Runtime("EXTERNAL name(id)\nYou enter {name(\"tavern\")}.");

        Assert.Throws<StoryReadException>(() => runtime.Read(World, 0));
    }

    [Fact]
    public void Read_WhenTheStoryCannotContinue_Throws()
    {
        var runtime = Runtime("The end.");
        runtime.ReadAll(World);

        Assert.True(runtime.HasEnded);
        Assert.Throws<InvalidOperationException>(() => runtime.Read(World, 0));
    }

    [Fact]
    public void Load_SomethingThatIsNotAStory_Throws()
    {
        Assert.Throws<StoryLoadException>(() => new StoryRuntime("broken", "{ not ink }"));
        Assert.Throws<ArgumentException>(() => new StoryRuntime("", Json("Hi.")));
    }

    [Fact]
    public void Load_AcceptsAByteOrderMark()
    {
        var runtime = new StoryRuntime("bom", "﻿" + Json("Hi."));

        Assert.Equal("Hi.", runtime.Read(World, 0).Text);
        Assert.Equal("bom", ((BlipsAndBlops.EventBus.Model.IIdentifiable)runtime).Id);
    }

    private sealed record Cue(string Name) : IStoryDirection;

    /// <summary>Binds <c>cue(name)</c> and <c>hush()</c> as directions, counting how often they run.</summary>
    private static StoryRuntime WithCues(string source, List<string> calls)
    {
        var runtime = Runtime(source);
        runtime.Direct<string>("cue", (_, name) =>
        {
            calls.Add(name);
            return new Cue(name);
        });
        runtime.Direct("hush", _ =>
        {
            calls.Add("hush");
            return new Cue("hush");
        });
        return runtime;
    }

    [Fact]
    public void Direct_GivesItsDirectionsWithTheRead_InTheOrderCalled_WithoutChangingTheWorld()
    {
        var runtime = WithCues("""
            EXTERNAL cue(name)
            EXTERNAL hush()
            ~ cue("lights")
            ~ hush()
            ~ cue("door")
            Curtain.
            """, []);

        var read = runtime.Read(World, revision: 0);

        Assert.Equal("Curtain.", read.Text);
        Assert.Equal([new Cue("lights"), new Cue("hush"), new Cue("door")], read.Directions);
        Assert.False(read.Transaction.HasChanges);
        Assert.Empty(read.Transaction.Calls);
    }

    [Fact]
    public void Direct_IsNeverRunByLookahead_SoEachReadHoldsOnlyItsOwnDirections()
    {
        var calls = new List<string>();
        var runtime = WithCues("""
            EXTERNAL cue(name)
            EXTERNAL hush()
            First line.
            ~ cue("door")
            Second line.
            Third line.
            """, calls);

        var first = runtime.Read(World, revision: 0);
        var second = runtime.Read(World, revision: 0);
        var third = runtime.Read(World, revision: 0);

        Assert.Empty(first.Directions);
        Assert.Equal([new Cue("door")], second.Directions);
        Assert.Empty(third.Directions);
        Assert.Equal(["door"], calls);
    }

    [Fact]
    public void Direct_ReadsTheWorldOfTheRead_AndFailsTheReadWhenItThrows()
    {
        var runtime = Runtime("""
            EXTERNAL cue(id)
            ~ cue("castle")
            Curtain.
            """);
        runtime.Direct<string>("cue", (world, id) => new Cue(world.Get<Location>(id).Name));

        var exception = Assert.Throws<StoryReadException>(() => runtime.Read(World, 0));

        Assert.IsType<UnknownWorldIdException>(exception.InnerException);
    }

    [Fact]
    public void Direct_TheSameNameTwice_Throws()
    {
        var runtime = Runtime("Hi.");
        runtime.Direct("hush", _ => new Cue("hush"));

        Assert.Throws<InvalidOperationException>(() => runtime.Direct("hush", _ => new Cue("again")));
        Assert.Throws<InvalidOperationException>(() => runtime.Query("hush", _ => 1));
    }

    private const string Waiting = """
        VAR on_time = false
        Ready.
        + [Go]
            {on_time: In time.|Too late.}
            -> END
        """;

    [Fact]
    public void SetVariable_AfterRestoreState_ChangesWhatTheStoryReadsOn()
    {
        var first = Runtime(Waiting);
        first.ReadAll(World);
        first.Choose(0);
        var saved = first.SaveState();

        var late = Runtime(Waiting);
        late.RestoreState(saved);
        var onTime = Runtime(Waiting);
        onTime.RestoreState(saved);
        onTime.SetVariable("on_time", true);

        Assert.Equal("Too late.", late.ReadAll(World).Text());
        Assert.Equal("In time.", onTime.ReadAll(World).Text());
        Assert.Equal(true, onTime.Variable("on_time"));
    }

    [Fact]
    public void SetVariable_ThatTheStoryDoesNotDeclare_Throws()
    {
        var runtime = Runtime(Waiting);

        var exception = Assert.Throws<StoryVariableException>(() => runtime.SetVariable("deadline", true));

        Assert.Equal("deadline", exception.Name);
        Assert.Null(runtime.Variable("deadline"));
    }

    [Fact]
    public void SetVariable_DuringARead_FailsTheRead()
    {
        StoryRuntime? runtime = null;
        runtime = Runtime("""
            VAR on_time = false
            EXTERNAL set()
            Set {set()}.
            """);
        runtime.Query("set", _ =>
        {
            runtime.SetVariable("on_time", true);
            return 1;
        });

        Assert.Throws<StoryReadException>(() => runtime.Read(World, 0));
    }
}
