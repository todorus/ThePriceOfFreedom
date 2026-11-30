using System.Collections.Immutable;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Domain.Tests.driving.models;

public sealed class TrafficCarMixTests
{
    private static IEnumerable<TrafficCarId> Cars(int count = 20000) =>
        Enumerable.Range(0, count).Select(index => new TrafficCarId(index % 4, index / 4 - 500));

    private static TrafficCarMix Mix(params float[] weights) => new(weights.ToImmutableArray());

    private static double[] Shares(TrafficCarMix mix, int seed = 1)
    {
        var picks = Cars().Select(id => mix.Pick(id, seed)!.Value).ToArray();
        return Enumerable.Range(0, mix.Weights.Length)
            .Select(type => picks.Count(pick => pick == type) / (double)picks.Length)
            .ToArray();
    }

    [Fact]
    public void A_car_is_always_the_same_type()
    {
        var mix = Mix(1, 1, 1);

        Assert.All(Cars(500), id => Assert.Equal(mix.Pick(id, 7), mix.Pick(id, 7)));
    }

    [Theory]
    [InlineData(new[] { 1f, 1f }, new[] { 0.5, 0.5 })]
    [InlineData(new[] { 3f, 1f }, new[] { 0.75, 0.25 })]
    [InlineData(new[] { 1f, 2f, 7f }, new[] { 0.1, 0.2, 0.7 })]
    public void Types_appear_in_the_ratio_of_their_weights(float[] weights, double[] expected)
    {
        var shares = Shares(Mix(weights));

        for (var type = 0; type < expected.Length; type++)
            Assert.InRange(shares[type], expected[type] - 0.02, expected[type] + 0.02);
    }

    [Fact]
    public void A_type_without_weight_never_appears()
    {
        var shares = Shares(Mix(1, 0, -2, float.NaN, float.PositiveInfinity, 1));

        Assert.Equal([0.0, 0.0, 0.0, 0.0], shares[1..5]);
        Assert.InRange(shares[0], 0.48, 0.52);
    }

    [Fact]
    public void A_single_type_is_every_car()
    {
        Assert.All(Cars(500), id => Assert.Equal(0, Mix(0.3f).Pick(id, 1)));
    }

    [Theory]
    [InlineData(new float[0])]
    [InlineData(new[] { 0f, 0f })]
    [InlineData(new[] { -1f, float.NaN })]
    public void Without_a_usable_weight_no_type_is_picked(float[] weights)
    {
        var mix = Mix(weights);

        Assert.True(mix.IsEmpty);
        Assert.Null(mix.Pick(new TrafficCarId(0, 0), 1));
    }

    [Fact]
    public void A_default_mix_picks_nothing()
    {
        var mix = new TrafficCarMix(default(ImmutableArray<float>));

        Assert.True(mix.IsEmpty);
        Assert.Null(mix.Pick(new TrafficCarId(0, 0), 1));
    }

    [Fact]
    public void Another_seed_gives_other_cars_their_types()
    {
        var mix = Mix(1, 1);
        var ids = Cars(500).ToArray();

        Assert.NotEqual(ids.Select(id => mix.Pick(id, 1)), ids.Select(id => mix.Pick(id, 2)));
    }

    [Fact]
    public void Neighbouring_cars_are_not_all_one_type()
    {
        var mix = Mix(1, 1);
        var lane = Enumerable.Range(0, 20).Select(slot => mix.Pick(new TrafficCarId(1, slot), 3)).ToArray();

        Assert.Contains(0, lane.Cast<int>());
        Assert.Contains(1, lane.Cast<int>());
    }
}
