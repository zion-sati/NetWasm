// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Of the stores that count, those of a local that may be a state too. Not a state is a local whose every load moves it on or
// tests its order against a number: it is its loop's counter, and a path for the number it starts at would only copy an
// iteration. Nor is one that is besides only compared with one number, and starts at one number, as the index ElementAt counts
// down to 0: once it has counted, no path knows its number again. A counter the loop computes with, as with an index, is a
// state: the copy of its first round folds.
internal sealed class StateCountingStoreFinder(ICountingStoreFinder counting) : ICountingStoreFinder
{
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));

    public ImmutableHashSet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var found = _counting.Find(instructions);
        if (found.IsEmpty) return found;
        // A rewrite before may have left nops between the instructions.
        var code = instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        var several = LocalsOfSeveralNumbers(code, found);
        var states = Enumerable.Range(0, code.Length)
            .Where(index => code[index].Operation == CilOperation.LoadLocal && !OnlyCounts(code, index, found) &&
                (!TestsOneNumber(code, index) || several.Contains(Local(code[index]))))
            .Select(index => Local(code[index])).ToHashSet();
        return [.. code.Where(instruction => found.Contains(instruction.Offset) && states.Contains(Local(instruction)))
            .Select(static instruction => instruction.Offset)];
    }

    // The locals whose stores that don't count store more than one number; a store of anything else may store any.
    private static HashSet<int> LocalsOfSeveralNumbers(CilInstruction[] code, ImmutableHashSet<int> counting) =>
        [.. Enumerable.Range(1, code.Length - 1)
            .Where(index => code[index].Operation == CilOperation.StoreLocal && !counting.Contains(code[index].Offset))
            .GroupBy(index => Local(code[index]), index => (code[index - 1].Operand as CilOperand.ConstantI4)?.Value)
            .Where(static stored => stored.Contains(null) || stored.Distinct().Skip(1).Any())
            .Select(static stored => stored.Key)];

    // Whether the load's value is only told from one number: from zero by a branch, or by a comparison with a constant.
    private static bool TestsOneNumber(CilInstruction[] code, int load) =>
        load + 1 < code.Length && (code[load + 1].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ||
            load + 2 < code.Length && code[load + 1].Operation == CilOperation.LoadInt32 &&
            code[load + 2].Operation is CilOperation.CompareEqual or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual);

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
