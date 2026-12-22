// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The relation a comparison checks between its left and right operands.
internal enum ComparisonRelation { Equal, NotEqual, Less, LessOrEqual, Greater, GreaterOrEqual }

// The comparison that keeps a loop going: its relation, whether it compares unsigned, and the last instructions of its
// left and right operands; no right one when the branch tests one value against zero.
internal sealed record LoopExitTest(ComparisonRelation Relation, bool Unsigned, int Left, int? Right);

internal interface ILoopExitTestReader
{
    // The comparison that keeps the loop going at the end of an exiting block, one with a successor in the loop and
    // one outside it; null when its branch reads no comparison of two operands, or of one value with zero, wholly in
    // the block.
    LoopExitTest? Read(LoopMethod method, ImmutableHashSet<int> loop, int block);
}

// The block ends in a two-operand branch, or in brtrue or brfalse of the value the instruction just before it pushes:
// a comparison's relation, or else the value against zero (brtrue is taken when it is not zero). The branch stays in
// the loop when it is taken exactly when its target is in the loop, so the relation is the branch's own or its
// negation. Switches are lowered when IL is decoded and leave needs a protected region, so an exiting block ends in
// one of these branches.
internal sealed class LoopExitTestReader(IOperandPairReader operands) : ILoopExitTestReader
{
    private readonly IOperandPairReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));

    // The relation each two-operand branch tests, and whether it compares unsigned.
    private static readonly FrozenDictionary<CilOperation, (ComparisonRelation Relation, bool Unsigned)> Branches =
        new Dictionary<CilOperation, (ComparisonRelation, bool)>
        {
            [CilOperation.BranchIfEqual] = (ComparisonRelation.Equal, false),
            [CilOperation.BranchIfNotEqual] = (ComparisonRelation.NotEqual, false),
            [CilOperation.BranchIfLessThanSigned] = (ComparisonRelation.Less, false),
            [CilOperation.BranchIfLessThanUnsigned] = (ComparisonRelation.Less, true),
            [CilOperation.BranchIfLessThanOrEqualSigned] = (ComparisonRelation.LessOrEqual, false),
            [CilOperation.BranchIfLessThanOrEqualUnsigned] = (ComparisonRelation.LessOrEqual, true),
            [CilOperation.BranchIfGreaterThanSigned] = (ComparisonRelation.Greater, false),
            [CilOperation.BranchIfGreaterThanUnsigned] = (ComparisonRelation.Greater, true),
            [CilOperation.BranchIfGreaterThanOrEqualSigned] = (ComparisonRelation.GreaterOrEqual, false),
            [CilOperation.BranchIfGreaterThanOrEqualUnsigned] = (ComparisonRelation.GreaterOrEqual, true),
        }.ToFrozenDictionary();

    // The relation each comparison computes, and whether it compares unsigned.
    private static readonly FrozenDictionary<CilOperation, (ComparisonRelation Relation, bool Unsigned)> Comparisons =
        new Dictionary<CilOperation, (ComparisonRelation, bool)>
        {
            [CilOperation.CompareEqual] = (ComparisonRelation.Equal, false),
            [CilOperation.CompareLessThanSigned] = (ComparisonRelation.Less, false),
            [CilOperation.CompareLessThanUnsigned] = (ComparisonRelation.Less, true),
            [CilOperation.CompareGreaterThanSigned] = (ComparisonRelation.Greater, false),
            [CilOperation.CompareGreaterThanUnsigned] = (ComparisonRelation.Greater, true),
        }.ToFrozenDictionary();

    public LoopExitTest? Read(LoopMethod method, ImmutableHashSet<int> loop, int block)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        var instructions = method.Body.Instructions;
        var start = method.BlockStarts[block];
        var end = start + method.Graph.Blocks[block].Instructions.Length - 1;
        LoopExitTest? taken = instructions[end].Operation switch
        {
            CilOperation.BranchIfTrue => Tested(instructions, start, end - 1),
            CilOperation.BranchIfFalse => Tested(instructions, start, end - 1) is { } tested
                ? tested with { Relation = Negated(tested.Relation) }
                : null,
            var branch => _operands.Read(instructions, start, end - 1) is { } pair
                ? new LoopExitTest(Branches[branch].Relation, Branches[branch].Unsigned, pair.Left, pair.Right)
                : null,
        };
        if (taken is null) return null;
        return loop.Contains(method.Graph.GetConditionalTargets(block).Taken)
            ? taken
            : taken with { Relation = Negated(taken.Relation) };
    }

    // What brtrue tests of the value instructions[at] pushes, when that instruction is in the block: a comparison's
    // relation, when both its operands lie in the block too, or else that the value is not zero.
    private LoopExitTest? Tested(ImmutableArray<CilInstruction> instructions, int start, int at)
    {
        if (at < start) return null;
        if (!Comparisons.TryGetValue(instructions[at].Operation, out var compared)) return new(ComparisonRelation.NotEqual, false, at, null);
        return _operands.Read(instructions, start, at - 1) is { } pair
            ? new(compared.Relation, compared.Unsigned, pair.Left, pair.Right)
            : null;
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
