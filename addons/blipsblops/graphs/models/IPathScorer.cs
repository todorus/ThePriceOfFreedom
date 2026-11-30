namespace BlipsAndBlops.Graphs;

public interface IPathScorer<TNode>
{
    double Estimate(TNode from, TNode goal);
}
