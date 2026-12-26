// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A two-operand branch compares its operands; brtrue and brfalse test the comparison just before them, or the value they
// take against zero. When an iteration matches where the branch is not taken, or brfalse is, the relation is negated, and
// with it what NaN answers: not (greater) is less, equal or unordered.
internal sealed class GuardComparisonReader : IGuardComparisonReader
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

    public GuardComparison Read(CilInstruction[] body, LoopGuard guard)
    {
        ArgumentNullException.ThrowIfNull(body);
        var branch = body[guard.Branch].Operation;
        var negated = !guard.Taken;
        if (Tests.TryGetValue(branch, out var test)) return Matching(test, negated, guard.Branch, againstZero: false);
        negated ^= branch == CilOperation.BranchIfFalse;
        var last = guard.Branch - 1;
        while (last >= 0 && body[last].Operation == CilOperation.Nop) last--;
        return last >= 0 && Tests.TryGetValue(body[last].Operation, out test)
            ? Matching(test, negated, last, againstZero: false)
            : Matching((ComparisonRelation.NotEqual, true), negated, guard.Branch, againstZero: true);
    }

    private static GuardComparison Matching((ComparisonRelation Relation, bool Suffixed) test, bool negated, int length, bool againstZero)
    {
        var equality = test.Relation is ComparisonRelation.Equal or ComparisonRelation.NotEqual;
        return new(negated ? Negated(test.Relation) : test.Relation, test.Suffixed && !equality, test.Suffixed != negated, length, againstZero);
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
