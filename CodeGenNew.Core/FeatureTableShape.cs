namespace CodeGenNew.Core;

/// <summary> The table is one of the tables of feature flags; <see cref="Role"/> says which (Flag, Override or PlanLink). </summary>
public sealed record FeatureTableShape(FeatureFlagPlan Plan, string Role);
