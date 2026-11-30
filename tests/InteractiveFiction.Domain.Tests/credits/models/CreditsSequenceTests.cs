using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Domain.Tests.credits.models;

public sealed class CreditsSequenceTests
{
    [Fact]
    public void TheCredits_OpenRollCloseAndLeave()
    {
        var (opening, open) = CreditsSequence.Hidden.Open();
        var (rolling, roll) = opening.OnOpened();
        var (closing, close) = rolling.OnRolled();
        var (done, leave) = closing.OnClosed();

        Assert.Equal(CreditsStep.Open, open);
        Assert.Equal(CreditsStep.Roll, roll);
        Assert.Equal(CreditsStep.Close, close);
        Assert.Equal(CreditsStep.Leave, leave);
        Assert.Equal(CreditsStage.Done, done.Stage);
        Assert.False(done.Skipped);
    }

    [Fact]
    public void ASecondPressOfTheEnd_DoesNothing()
    {
        var (opening, _) = CreditsSequence.Hidden.Open();

        Assert.Equal((opening, CreditsStep.None), opening.Open());
        var (rolling, _) = opening.OnOpened();
        Assert.Equal((rolling, CreditsStep.None), rolling.Open());
    }

    [Fact]
    public void ASkip_ClosesTheRollAndIsRemembered()
    {
        var rolling = Rolling();

        var (closing, close) = rolling.Skip();
        var (done, leave) = closing.OnClosed();

        Assert.Equal(CreditsStep.Close, close);
        Assert.Equal(CreditsStep.Leave, leave);
        Assert.True(done.Skipped);
    }

    [Fact]
    public void ASkip_OnlyCountsWhileTheCreditsRoll()
    {
        Assert.Equal(CreditsStep.None, CreditsSequence.Hidden.Skip().Item2);
        var (opening, _) = CreditsSequence.Hidden.Open();
        Assert.Equal((opening, CreditsStep.None), opening.Skip());
        var (closing, _) = Rolling().OnRolled();
        Assert.Equal((closing, CreditsStep.None), closing.Skip());
    }

    [Fact]
    public void TheRollsEnd_AfterASkip_ChangesNothing()
    {
        var (closing, _) = Rolling().Skip();

        Assert.Equal((closing, CreditsStep.None), closing.OnRolled());
    }

    [Fact]
    public void TheCredits_LeaveOnce()
    {
        var (closing, _) = Rolling().OnRolled();
        var (done, _) = closing.OnClosed();

        Assert.Equal((done, CreditsStep.None), done.OnClosed());
        Assert.Equal((done, CreditsStep.None), done.Open());
    }

    [Fact]
    public void StepsOutOfOrder_ChangeNothing()
    {
        var hidden = CreditsSequence.Hidden;

        Assert.Equal((hidden, CreditsStep.None), hidden.OnOpened());
        Assert.Equal((hidden, CreditsStep.None), hidden.OnRolled());
        Assert.Equal((hidden, CreditsStep.None), hidden.OnClosed());
    }

    private static CreditsSequence Rolling() => CreditsSequence.Hidden.Open().Item1.OnOpened().Item1;
}
