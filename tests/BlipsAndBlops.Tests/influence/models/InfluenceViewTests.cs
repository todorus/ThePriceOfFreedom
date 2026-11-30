using BlipsAndBlops.Influence;

namespace BlipsAndBlops.Tests.influence.models;

public sealed class InfluenceViewTests
{
    private static int Sum(IReadOnlyList<int[]> sources) => sources.Sum(values => values.Sum());

    [Fact]
    public void Remerge_ReusesTheViewWhileItsSourceInstancesAreUnchanged()
    {
        int[] a = [1, 2], b = [3], unrelated = [100];
        var layers = new Dictionary<string, int[]> { ["a"] = a, ["b"] = b, ["x"] = unrelated };
        var view = InfluenceView<string, int[], int>.Merge(["a", "b"], layers, Sum);

        layers["x"] = [200];
        var reused = view.Remerge(["a", "b"], layers, Sum);

        Assert.Equal(6, view.Result);
        Assert.Same(view, reused);
    }

    [Fact]
    public void Remerge_MergesAgainWhenASourceIsReplacedAddedOrRemoved()
    {
        var layers = new Dictionary<string, int[]> { ["a"] = [1, 2], ["b"] = [3], ["c"] = [10] };
        var view = InfluenceView<string, int[], int>.Merge(["a", "b"], layers, Sum);

        layers["b"] = [4];
        var replaced = view.Remerge(["a", "b"], layers, Sum);
        var added = replaced.Remerge(["a", "b", "c"], layers, Sum);
        var removed = added.Remerge(["a"], layers, Sum);

        Assert.NotSame(view, replaced);
        Assert.Equal(7, replaced.Result);
        Assert.Equal(17, added.Result);
        Assert.Equal(3, removed.Result);
        Assert.Equal(["a"], removed.Dependencies);
    }

    [Fact]
    public void Merge_RejectsADependencyWithoutASourceLayer()
    {
        var layers = new Dictionary<string, int[]> { ["a"] = [1] };

        Assert.Throws<KeyNotFoundException>(() => InfluenceView<string, int[], int>.Merge(["a", "missing"], layers, Sum));
    }
}
