namespace BlipsAndBlops.Influence;

public readonly record struct InfluenceContribution<TLayerKey, TValue>(
    TLayerKey LayerKey,
    TValue Value);
