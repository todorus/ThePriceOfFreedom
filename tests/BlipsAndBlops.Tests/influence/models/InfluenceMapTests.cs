using BlipsAndBlops.Influence;

namespace BlipsAndBlops.Tests.influence.models;

public sealed class InfluenceMapTests
{
    private static readonly IEqualityComparer<int> IntEquality = EqualityComparer<int>.Default;
    private static readonly IComparer<int> IntOrder = Comparer<int>.Default;
    private static readonly IEqualityComparer<string> StringEquality = StringComparer.Ordinal;
    private static readonly IComparer<string> StringOrder = StringComparer.Ordinal;

    [Fact]
    public void Layer_EnumeratesSparselyInCallerProvidedOrderAndProjectsImmutably()
    {
        var source = new Dictionary<int, string> { [4] = "four", [1] = "one" };
        var layer = new InfluenceLayer<int, string>(source, IntEquality, IntOrder);
        source[2] = "two";

        Assert.Equal([1, 4], layer.Select(pair => pair.Key));
        Assert.False(layer.Contains(2));
        Assert.Equal([3, 4], layer.Select((_, value) => value.Length).Select(pair => pair.Value));
    }

    [Fact]
    public void Merge_CombinesOnlyPresentSparseValuesInLayerOrder()
    {
        var first = Layer((2, 20), (1, 10));
        var second = Layer((1, 5), (3, 30));

        var merged = InfluenceLayer<int, int>.Merge(
            [first, second], IntEquality, IntOrder, (_, values) => values.Sum());

        Assert.Equal([(1, 15), (2, 20), (3, 30)], merged.Select(pair => (pair.Key, pair.Value)));
    }

    [Fact]
    public void Map_OrdersLayersAndCollapseRetainsContributorKeys()
    {
        var map = Map(("bravo", Layer((1, 2))), ("alpha", Layer((1, 3), (2, 4))));

        Assert.Equal(["alpha", "bravo"], map.Select(pair => pair.Key));
        var collapsed = map.Contributions(["bravo", "alpha"]);
        Assert.Equal(["alpha", "bravo"], collapsed[1].Select(item => item.LayerKey));
        Assert.Equal([3, 2], collapsed[1].Select(item => item.Value));
    }

    [Fact]
    public void Union_DoesNotSilentlyReplaceDuplicateLayers()
    {
        var first = Map(("same", Layer((1, 1))));
        var second = Map(("same", Layer((2, 2))));

        Assert.Throws<ArgumentException>(() => first.Union(second));
    }

    [Fact]
    public void Map_SetAndRemoveLayersReturnDeterministicIndependentMaps()
    {
        var original = Map(("bravo", Layer((2, 20))), ("alpha", Layer((1, 10))));

        var replaced = original.SetLayer("alpha", Layer((3, 30)));
        var removed = replaced.RemoveLayers(key => key.StartsWith('b'));

        Assert.Equal(["alpha", "bravo"], original.LayerKeys);
        Assert.Equal(10, original["alpha"][1]);
        Assert.Equal(30, replaced["alpha"][3]);
        Assert.Equal(["alpha"], removed.LayerKeys);
        Assert.Empty(removed.RemoveLayer("alpha"));
    }

    [Fact]
    public void EvaluationContractsValidateScoresWeightsAndWeightedMean()
    {
        var evaluators = new[]
        {
            new WeightedInfluenceEvaluator<int, string>(new ConstantEvaluator("first", 1), 1),
            new WeightedInfluenceEvaluator<int, string>(new ConstantEvaluator("second", -1), 3),
        };

        var result = InfluenceScoring.Evaluate(evaluators, 42);

        Assert.Equal(-0.5, result.Score);
        Assert.Equal(["first", "second"], result.Contributions.Select(value => value.Label));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InfluenceEvaluation("bad", 1.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WeightedInfluenceEvaluator<int, string>(new ConstantEvaluator("bad", 0), -1));
        Assert.Throws<ArgumentException>(() => InfluenceScoring.Evaluate(
            [new WeightedInfluenceEvaluator<int, string>(new ConstantEvaluator("zero", 0), 0)], 42));
    }

    [Fact]
    public void Constructors_RejectDuplicateLocationsAndLayerKeys()
    {
        Assert.Throws<ArgumentException>(() => Layer((1, 1), (1, 2)));
        Assert.Throws<ArgumentException>(() => Map(("same", Layer((1, 1))), ("same", Layer((2, 2)))));
    }

    private static InfluenceLayer<int, int> Layer(params (int Location, int Value)[] values) =>
        new(values.Select(value => KeyValuePair.Create(value.Location, value.Value)), IntEquality, IntOrder);

    private static InfluenceMap<string, int, int> Map(
        params (string Key, InfluenceLayer<int, int> Layer)[] layers) =>
        new(layers.Select(layer => KeyValuePair.Create(layer.Key, layer.Layer)),
            StringEquality, StringOrder, IntEquality, IntOrder);

    private sealed class ConstantEvaluator(string label, double score)
        : IInfluenceEvaluator<int, string>
    {
        public IReadOnlyCollection<string> Requirements => ["analysis"];
        public InfluenceEvaluation Evaluate(int context) => new(label, score);
    }
}
