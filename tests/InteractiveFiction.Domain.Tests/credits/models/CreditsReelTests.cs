using InteractiveFiction.Credits.Models;

namespace InteractiveFiction.Domain.Tests.credits.models;

public sealed class CreditsReelTests
{
    private static readonly ReelTiming Timing = new(TitleHold: 2f, Transition: 0.5f, CreditHold: 4f);

    private static ReelPair Silent(float minimum, float delay = 1f) => new(false, minimum, delay);

    private static ReelPair Voiced(float minimum, float delay = 1f) => new(true, minimum, delay);

    private static CreditsReel Reel(params ReelPair[][] credits) => CreditsReel.Start(credits, Timing);

    /// <summary>
    /// Advances in steps of <paramref name="step"/> until <paramref name="seconds"/> have passed, collecting the cues. The
    /// default step and every time in these tests are exact in binary, so every boundary falls on a step.
    /// </summary>
    private static (CreditsReel Reel, List<ReelCue> Cues) Run(CreditsReel reel, float seconds, float step = 0.25f)
    {
        var cues = new List<ReelCue>();
        for (var passed = 0f; passed < seconds - 1e-4f; passed += step)
        {
            (reel, var cue) = reel.Advance(step);
            if (cue.Kind != ReelCueKind.None)
                cues.Add(cue);
        }
        return (reel, cues);
    }

    /// <summary>Advances until <paramref name="kind"/> is cued, and returns the time it took.</summary>
    private static (CreditsReel Reel, ReelCue Cue, float Seconds) Until(CreditsReel reel, ReelCueKind kind, float step = 0.25f)
    {
        for (var passed = step; passed < 1000f; passed += step)
        {
            (reel, var cue) = reel.Advance(step);
            if (cue.Kind == kind)
                return (reel, cue, passed);
        }
        throw new InvalidOperationException($"The reel never cued {kind}.");
    }

    [Fact]
    public void TheTitle_HoldsCentred_ForItsHold()
    {
        var (reel, cues) = Run(Reel([Silent(1f)]), 1.75f);

        Assert.Equal(0f, reel.Position);
        Assert.Equal(-1, reel.Credit);
        Assert.Equal(ReelPhase.Holding, reel.Phase);
        Assert.Empty(cues);
    }

    [Fact]
    public void AfterTheTitle_TheFirstCreditMovesIn_AndItsFirstPairStarts()
    {
        var (moving, _) = Run(Reel([Silent(1f), Silent(1f)]), 2.25f);
        Assert.Equal(ReelPhase.Moving, moving.Phase);
        Assert.InRange(moving.Position, 0.001f, 0.51f);

        var (arrived, cues) = Run(moving, 0.25f);

        Assert.Equal(ReelPhase.Showing, arrived.Phase);
        Assert.Equal(1f, arrived.Position);
        Assert.Equal(0, arrived.Credit);
        Assert.Equal(0, arrived.PairIndex);
        Assert.Equal([new ReelCue(ReelCueKind.Arrived, 0, 0)], cues);
    }

    [Fact]
    public void TheMove_EasesInAndOut()
    {
        var moving = Reel([Silent(1f)]) with { Phase = ReelPhase.Moving };

        Assert.Equal(0.5f, (moving with { Elapsed = 0.25f }).Position, 4);
        Assert.InRange((moving with { Elapsed = 0.125f }).Position, 0.01f, 0.24f);
        Assert.InRange((moving with { Elapsed = 0.375f }).Position, 0.76f, 0.99f);
        Assert.Equal(0f, moving.Position);
    }

    [Fact]
    public void APairWithoutSound_ShowsForItsMinimum_ThenPausesForItsDelay_BeforeTheNext()
    {
        var (arrived, _, _) = Until(Reel([Silent(1.5f, delay: 0.75f), Silent(1f)]), ReelCueKind.Arrived);

        var (showing, _) = Run(arrived, 1.25f);
        Assert.Equal(ReelPhase.Showing, showing.Phase);

        var (pausing, _) = Run(showing, 0.25f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);

        var (_, cue, seconds) = Until(pausing, ReelCueKind.Pair);
        Assert.Equal(new ReelCue(ReelCueKind.Pair, 0, 1), cue);
        Assert.Equal(0.75f, seconds);
    }

    [Fact]
    public void EachPair_HoldsForItsOwnMinimum()
    {
        var (arrived, _, _) = Until(Reel([Silent(0.5f, delay: 0.25f), Silent(2f, delay: 0.25f), Silent(1f, delay: 0.25f)]), ReelCueKind.Arrived);

        var (second, _, first) = Until(arrived, ReelCueKind.Pair);
        var (_, _, middle) = Until(second, ReelCueKind.Pair);

        // Each pair's minimum, then its delay.
        Assert.Equal(0.75f, first, 3);
        Assert.Equal(2.25f, middle, 3);
    }

    [Fact]
    public void APairWithSound_HoldsUntilItIsHeard_WhenTheSoundIsLongerThanItsMinimum()
    {
        // A designer's minimum shorter than the sample never cuts the sample short.
        var (arrived, _, _) = Until(Reel([Voiced(0.5f, delay: 1f), Silent(1f)]), ReelCueKind.Arrived);

        var (waiting, cues) = Run(arrived, 10f);
        Assert.Equal(ReelPhase.Showing, waiting.Phase);
        Assert.Empty(cues);

        // The step that finds it heard starts the delay, and counts towards it.
        var (pausing, _) = waiting.OnHeard(0, 0).Advance(0.25f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);
        Assert.Equal(0.25f, pausing.Elapsed, 4);
        var (_, cue, seconds) = Until(pausing, ReelCueKind.Pair);
        Assert.Equal(new ReelCue(ReelCueKind.Pair, 0, 1), cue);
        Assert.Equal(0.75f, seconds, 3);
    }

    [Fact]
    public void APairWithSound_HoldsForItsMinimum_WhenTheSoundEndsFirst()
    {
        var (arrived, _, _) = Until(Reel([Voiced(3f), Silent(1f)]), ReelCueKind.Arrived);

        var (heard, _) = Run(arrived.OnHeard(0, 0), 2.75f);
        Assert.Equal(ReelPhase.Showing, heard.Phase);

        var (pausing, _) = heard.Advance(0.25f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);
    }

    [Fact]
    public void TheLastPairsDelay_IsThePauseBeforeTheNextCreditMovesIn()
    {
        var (arrived, _, _) = Until(Reel([Silent(1f, delay: 1.5f)], [Silent(1f)]), ReelCueKind.Arrived);

        var (pausing, _) = Run(arrived, 1f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);
        var (stillPausing, _) = Run(pausing, 1.25f);
        Assert.Equal(ReelPhase.Pausing, stillPausing.Phase);

        var (moving, _) = stillPausing.Advance(0.25f);
        Assert.Equal(ReelPhase.Moving, moving.Phase);
        var (_, cue, _) = Until(moving, ReelCueKind.Arrived);
        Assert.Equal(new ReelCue(ReelCueKind.Arrived, 1, 0), cue);
    }

    [Fact]
    public void ACreditWithoutPairs_HoldsForTheCreditHold()
    {
        var (arrived, cue, _) = Until(Reel([], [Silent(1f)]), ReelCueKind.Arrived);
        Assert.Equal(new ReelCue(ReelCueKind.Arrived, 0, -1), cue);
        Assert.Equal(ReelPhase.Holding, arrived.Phase);

        var (held, _) = Run(arrived, 3.75f);
        Assert.Equal(ReelPhase.Holding, held.Phase);

        var (moving, _) = held.Advance(0.25f);
        Assert.Equal(ReelPhase.Moving, moving.Phase);
    }

    [Fact]
    public void Heard_ForAnotherPairOrCredit_IsIgnored()
    {
        var (arrived, _, _) = Until(Reel([Voiced(1f), Voiced(1f)], [Voiced(1f)]), ReelCueKind.Arrived);

        Assert.Same(arrived, arrived.OnHeard(0, 1));
        Assert.Same(arrived, arrived.OnHeard(1, 0));
        Assert.Same(arrived, arrived.OnHeard(-1, -1));
        var start = Reel([Voiced(1f)]);
        Assert.Same(start, start.OnHeard(0, 0));
    }

    [Fact]
    public void Heard_LateForAPairThatIsOver_IsIgnored()
    {
        var (arrived, _, _) = Until(Reel([Voiced(1f), Voiced(1f)]), ReelCueKind.Arrived);
        var (second, _, _) = Until(arrived.OnHeard(0, 0), ReelCueKind.Pair);

        Assert.Same(second, second.OnHeard(0, 0));
        var (waiting, _) = Run(second, 5f);
        Assert.Equal(ReelPhase.Showing, waiting.Phase);
    }

    [Fact]
    public void Heard_WhilePausingOrMoving_IsIgnored()
    {
        var (arrived, _, _) = Until(Reel([Voiced(0f, delay: 1f)], [Voiced(1f)]), ReelCueKind.Arrived);
        var (pausing, _) = arrived.OnHeard(0, 0).Advance(0.25f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);
        Assert.Same(pausing, pausing.OnHeard(0, 0));

        var (moving, _) = Run(pausing, 1f);
        Assert.Equal(ReelPhase.Moving, moving.Phase);
        Assert.Same(moving, moving.OnHeard(0, 0));
        Assert.Same(moving, moving.OnHeard(1, 0));
    }

    [Fact]
    public void EveryPairOfEveryCredit_StartsInTurn_AndTheLastEndsTheCredits()
    {
        var reel = Reel([Voiced(1f), Silent(1f)], [], [Voiced(1f)]);
        var cues = new List<ReelCue>();
        for (var tick = 0; tick < 4000 && reel.Phase != ReelPhase.Over; tick++)
        {
            (reel, var cue) = reel.Advance(0.05f);
            if (cue.Kind is ReelCueKind.Arrived or ReelCueKind.Pair && cue.Pair >= 0)
                reel = reel.OnHeard(cue.Credit, cue.Pair);
            if (cue.Kind != ReelCueKind.None)
                cues.Add(cue);
        }

        Assert.Equal(
            [
                new ReelCue(ReelCueKind.Arrived, 0, 0), new ReelCue(ReelCueKind.Pair, 0, 1),
                new ReelCue(ReelCueKind.Arrived, 1, -1),
                new ReelCue(ReelCueKind.Arrived, 2, 0),
                new ReelCue(ReelCueKind.Over),
            ],
            cues);
        Assert.Equal(3f, reel.Position);
        Assert.Equal(ReelCue.None, reel.Advance(1f).Cue);
        Assert.Same(reel, reel.Advance(1f).Next);
    }

    [Fact]
    public void TheCredits_TakeEveryHoldDelayAndMove()
    {
        var reel = Reel([Silent(1f, delay: 0.5f), Silent(2f, delay: 1f)], []);
        var passed = 0f;
        while (reel.Phase != ReelPhase.Over)
        {
            (reel, _) = reel.Advance(0.25f);
            passed += 0.25f;
        }

        // 2 s of title, two moves of 0.5 s, pairs of 1 + 0.5 and 2 + 1 s, and 4 s for the credit without pairs.
        Assert.Equal(11.5f, passed, 3);
    }

    [Fact]
    public void WithoutCredits_TheTitleHolds_ThenTheCreditsAreOver()
    {
        var (reel, cues) = Run(CreditsReel.Start([], Timing), 2.25f);

        Assert.Equal(ReelPhase.Over, reel.Phase);
        Assert.Equal([new ReelCue(ReelCueKind.Over)], cues);
        Assert.Equal(0f, reel.Position);
    }

    [Fact]
    public void AZeroTransition_JumpsToTheNextPage()
    {
        var reel = CreditsReel.Start([[]], new ReelTiming(0f, 0f, 0f));

        (reel, var first) = reel.Advance(0.016f);
        Assert.Equal(ReelPhase.Moving, reel.Phase);
        Assert.Equal(1f, reel.Position);
        Assert.Equal(ReelCue.None, first);

        (reel, var second) = reel.Advance(0.016f);
        Assert.Equal(new ReelCue(ReelCueKind.Arrived, 0, -1), second);
    }

    [Fact]
    public void ALargeStep_CrossesOneBoundary_AndCarriesWhatIsLeftOfIt()
    {
        var (moving, cue) = Reel([Silent(1f)], [Silent(1f)]).Advance(2.25f);

        Assert.Equal(ReelPhase.Moving, moving.Phase);
        Assert.Equal(0.25f, moving.Elapsed, 4);
        Assert.Equal(ReelCue.None, cue);

        var (arrived, arrival) = moving.Advance(100f);
        Assert.Equal(new ReelCue(ReelCueKind.Arrived, 0, 0), arrival);
        Assert.Equal(ReelPhase.Showing, arrived.Phase);

        var (pausing, _) = arrived.Advance(100f);
        Assert.Equal(ReelPhase.Pausing, pausing.Phase);
    }

    [Fact]
    public void NegativeTimesAndSteps_CountAsZero()
    {
        var reel = CreditsReel.Start([[new ReelPair(false, -1f, float.NaN)]], new ReelTiming(-1f, float.NaN, -2f));

        Assert.Equal(new ReelTiming(0f, 0f, 0f), reel.Timing);
        Assert.Equal(new ReelPair(false, 0f, 0f), reel.Credits[0][0]);
        Assert.Equal(0f, reel.Advance(-5f).Next.Elapsed);
        Assert.Equal(ReelPhase.Moving, reel.Advance(0f).Next.Phase);
    }

    [Fact]
    public void Start_SkipsMissingPairs_AndCreditsWithoutAList()
    {
        var reel = CreditsReel.Start([null!, [Silent(1f), null!]], Timing);

        Assert.Equal(2, reel.Credits.Count);
        Assert.Empty(reel.Credits[0]);
        Assert.Single(reel.Credits[1]);
    }
}
