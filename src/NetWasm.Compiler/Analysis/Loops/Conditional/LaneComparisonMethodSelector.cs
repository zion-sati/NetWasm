// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Vector128's comparisons are ordered: a lane with NaN on either side is clear. So a relation that also holds for NaN is
// the complement of the opposite ordered one, less or unordered being not (greater or equal), and never the ordered
// relation itself. Not equal is the complement of equal for integers and floating values alike: Vector128 has no such
// comparison, and NaN differs from everything.
internal sealed class LaneComparisonMethodSelector : ILaneComparisonMethodSelector
{
    public LaneComparisonMethod Select(ComparisonRelation relation, bool unordered) => (relation, unordered) switch
    {
        (ComparisonRelation.NotEqual, _) => new("Equals", true),
        (ComparisonRelation.Equal, _) => new("Equals", false),
        (ComparisonRelation.Less, false) => new("LessThan", false),
        (ComparisonRelation.LessOrEqual, false) => new("LessThanOrEqual", false),
        (ComparisonRelation.Greater, false) => new("GreaterThan", false),
        (ComparisonRelation.GreaterOrEqual, false) => new("GreaterThanOrEqual", false),
        (ComparisonRelation.Less, true) => new("GreaterThanOrEqual", true),
        (ComparisonRelation.LessOrEqual, true) => new("GreaterThan", true),
        (ComparisonRelation.Greater, true) => new("LessThanOrEqual", true),
        _ => new("LessThan", true),
    };
}
