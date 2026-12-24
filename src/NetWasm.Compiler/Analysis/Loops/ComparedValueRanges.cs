// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The ranges of the two values a method's comparisons and two-operand branches compare.
internal interface IComparedValueRanges
{
    // The ranges of the left and right operands the instruction at index compares, or null when control never reaches
    // it, it compares no two values, or they are not integers of one size, 32 or 64 bits.
    (IntegerRange Left, IntegerRange Right)? Find(int index);
}

// A virtual Proxy over the range analysis, which runs over the whole method: it runs once, the first time any comparison's ranges are asked
// for, at every comparison and two-operand branch together; a method whose loops need none never runs it.
internal sealed class LazyComparedValueRanges(
    ImmutableArray<CilInstruction> instructions, ValidatedControlFlowGraph graph, IIntegerRangeAnalysis analysis)
    : IComparedValueRanges
{
    private readonly ValidatedControlFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));
    private readonly IIntegerRangeAnalysis _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? _stacks;

    public (IntegerRange Left, IntegerRange Right)? Find(int index)
    {
        var offset = instructions[index].Offset;
        if (!Compares(instructions[index].Operation)) return null;
        _stacks ??= _analysis.StacksAt(_graph, Comparisons());
        // Code control never reaches has no ranges.
        if (!_stacks.TryGetValue(offset, out var stack)) return null;
        // Only a 32- or 64-bit integer has a range, and CIL compares values of one kind or an int with a native int.
        return stack[^2] is { } left && stack[^1] is { } right ? (left, right) : null;
    }

    private HashSet<int> Comparisons()
    {
        var offsets = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            if (Compares(instruction.Operation)) offsets.Add(instruction.Offset);
        }
        return offsets;
    }

    private static bool Compares(CilOperation operation) => operation is
        CilOperation.CompareEqual or CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
        CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfEqual or
        CilOperation.BranchIfNotEqual or CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
        CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned or
        CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
        CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned;
}
