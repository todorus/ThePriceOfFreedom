using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class SignPickTests
{
    [Fact]
    public void There_is_nothing_to_pick_from_an_empty_collection()
    {
        Assert.Null(SignPick.Index(7, 0, 0));
    }

    [Fact]
    public void It_always_picks_one_of_the_signs_and_the_same_one_every_time()
    {
        foreach (var seed in Enumerable.Range(-50, 100))
        {
            foreach (var slot in new[] { 0, 1 })
            {
                var pick = SignPick.Index(seed, slot, 3);
                Assert.NotNull(pick);
                Assert.InRange(pick.Value, 0, 2);
                Assert.Equal(pick, SignPick.Index(seed, slot, 3));
            }
        }
    }

    [Fact]
    public void Every_sign_comes_up_and_the_two_slots_of_a_gantry_differ_now_and_then()
    {
        var seeds = Enumerable.Range(0, 200).ToList();

        Assert.Equal([0, 1, 2], seeds.Select(seed => SignPick.Index(seed, 0, 3)!.Value).Distinct().Order());
        Assert.Contains(seeds, seed => SignPick.Index(seed, 0, 3) != SignPick.Index(seed, 1, 3));
    }
}
