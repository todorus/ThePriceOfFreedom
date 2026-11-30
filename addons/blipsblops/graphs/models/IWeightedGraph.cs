using System.Collections.Generic;

namespace BlipsAndBlops.Graphs;

public interface IWeightedGraph<TNode, TTraversal>
{
    IEnumerable<WeightedEdge<TNode, TTraversal>> GetEdges(TNode node);
}
