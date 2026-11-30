using System.Collections.Generic;

namespace BlipsAndBlops.Influence;

/// <summary>Purely derives one or more immutable influence layers from a state snapshot.</summary>
public interface IInfluenceAnalyzer<in TState, out TLayer>
{
    IEnumerable<TLayer> Analyze(TState state);
}
