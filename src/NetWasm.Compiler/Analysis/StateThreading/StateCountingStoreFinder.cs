// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Of the stores that count, those of a local that may be a state too. One whose every load moves it on or tests its order
// against a number tells no number it holds from the next: it is its loop's counter, and a path for the number it starts at
// would only be an iteration copied.
internal sealed class StateCountingStoreFinder(ICountingStoreFinder counting) : ICountingStoreFinder
{
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public ImmutableHashSet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var found = _counting.Find(instructions);
        if (found.IsEmpty) return found;
        // A rewrite before may have left nops between the instructions.
        var code = instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var states = Enumerable.Range(0, code.Length)
            .Where(index => code[index].Operation == CilOperation.LoadLocal && !OnlyCounts(code, index, found))
            .Select(index => Local(code[index])).ToHashSet();
        return [.. code.Where(instruction => found.Contains(instruction.Offset) && states.Contains(Local(instruction)))
            .Select(static instruction => instruction.Offset)];
    }

    // Whether the load's value goes to an order test against a number, to the store that moves the same local on, or to nothing,
    // as a test the ranges settled leaves it.
    private static bool OnlyCounts(CilInstruction[] code, int load, ImmutableHashSet<int> counting) =>
        load + 3 < code.Length && code[load + 1].Operation == CilOperation.LoadInt32 && code[load + 2].Operation switch
        {
            CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
            CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
            CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned => true,
            CilOperation.Add or CilOperation.Subtract => code[load + 3].Operation == CilOperation.Pop || counting.Contains(code[load + 3].Offset),
            _ => false,
        };

    private static int Local(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
