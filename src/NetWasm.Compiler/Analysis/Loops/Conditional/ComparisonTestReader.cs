// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A negated test has the opposite relation, and with it answers the other way for NaN: not (greater) is less, equal or unordered.
internal sealed class ComparisonTestReader : IComparisonTestReader
{
    private static readonly FrozenDictionary<CilOperation, (ComparisonRelation Relation, bool Suffixed)> Tests =
        new Dictionary<CilOperation, (ComparisonRelation, bool)>
        {
            [CilOperation.BranchIfEqual] = (ComparisonRelation.Equal, false),
            [CilOperation.BranchIfNotEqual] = (ComparisonRelation.NotEqual, true),
            [CilOperation.BranchIfLessThanSigned] = (ComparisonRelation.Less, false),
            [CilOperation.BranchIfLessThanUnsigned] = (ComparisonRelation.Less, true),
            [CilOperation.BranchIfLessThanOrEqualSigned] = (ComparisonRelation.LessOrEqual, false),
            [CilOperation.BranchIfLessThanOrEqualUnsigned] = (ComparisonRelation.LessOrEqual, true),
            [CilOperation.BranchIfGreaterThanSigned] = (ComparisonRelation.Greater, false),
            [CilOperation.BranchIfGreaterThanUnsigned] = (ComparisonRelation.Greater, true),
            [CilOperation.BranchIfGreaterThanOrEqualSigned] = (ComparisonRelation.GreaterOrEqual, false),
            [CilOperation.BranchIfGreaterThanOrEqualUnsigned] = (ComparisonRelation.GreaterOrEqual, true),
            [CilOperation.CompareEqual] = (ComparisonRelation.Equal, false),
            [CilOperation.CompareLessThanSigned] = (ComparisonRelation.Less, false),
            [CilOperation.CompareLessThanUnsigned] = (ComparisonRelation.Less, true),
            [CilOperation.CompareGreaterThanSigned] = (ComparisonRelation.Greater, false),
            [CilOperation.CompareGreaterThanUnsigned] = (ComparisonRelation.Greater, true),
        }.ToFrozenDictionary();

    public ComparisonTest? Read(CilOperation operation, bool negated)
    {
        if (!Tests.TryGetValue(operation, out var test)) return null;
        var equality = test.Relation is ComparisonRelation.Equal or ComparisonRelation.NotEqual;
        return new(negated ? Negated(test.Relation) : test.Relation, test.Suffixed && !equality, test.Suffixed != negated);
    }

    private static ComparisonRelation Negated(ComparisonRelation relation) => relation switch
    {
        ComparisonRelation.Equal => ComparisonRelation.NotEqual,
        ComparisonRelation.NotEqual => ComparisonRelation.Equal,
        ComparisonRelation.Less => ComparisonRelation.GreaterOrEqual,
        ComparisonRelation.GreaterOrEqual => ComparisonRelation.Less,
        ComparisonRelation.LessOrEqual => ComparisonRelation.Greater,
        _ => ComparisonRelation.LessOrEqual,
    };
}
