// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

// The local is set to numbers and moved by them, and every other load of it adds or subtracts one or tests for one, so the
// whole of it can be moved by a number: int arithmetic wraps, and so do the numbers. An order would not stay the same.
internal sealed class CounterReader : ICounterReader
{
    public ImmutableArray<CounterNumber> Read(CilMethodBody body, IReadOnlySet<int> entries, LocalUses uses)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(uses);
        var code = body.Instructions;
        var starts = new List<int>();
        var moved = new HashSet<int>();
        foreach (var store in uses.Stores)
        {
            var value = Before(code, entries, store);
            if (Number(code, value) is not null)
            {
                starts.Add(value);
                continue;
            }
            if (value < 0 || code[value].Operation is not (CilOperation.Add or CilOperation.Subtract)) return [];
            var number = Before(code, entries, value);
            var load = Before(code, entries, number);
            if (Number(code, number) is null || uses.Loads.BinarySearch(load) < 0) return [];
            moved.Add(load);
        }
        if (moved.Count == 0) return [];
        var read = new List<(int Number, CilOperation User)>();
        foreach (var load in uses.Loads.Where(load => !moved.Contains(load)))
        {
            var number = After(code, entries, load);
            var user = After(code, entries, number);
            if (Number(code, number) is null || user < 0 || code[user].Operation is not (CilOperation.Add or CilOperation.Subtract or
                CilOperation.CompareEqual or CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual))
            {
                return [];
            }
            read.Add((number, code[user].Operation));
        }
        var start = read.Where(static use => use.User == CilOperation.Subtract).Select(use => Number(code, use.Number)!.Value).FirstOrDefault();
        return start == 0 ? [] :
        [
            .. starts.Select(number => new CounterNumber(number, unchecked(Number(code, number)!.Value - start))),
            .. read.Select(use => new CounterNumber(use.Number,
                unchecked(Number(code, use.Number)!.Value + (use.User == CilOperation.Add ? start : -start)))),
        ];
    }

    private static int? Number(ImmutableArray<CilInstruction> code, int index) =>
        index >= 0 && code[index] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ? value : null;

    // The instruction that always runs right before the one at an index, or -1; also for an index that is -1 itself.
    private static int Before(ImmutableArray<CilInstruction> code, IReadOnlySet<int> entries, int index)
    {
        while (index > 0 && !entries.Contains(code[index].Offset))
        {
            if (code[--index].Operation != CilOperation.Nop) return index;
        }
        return -1;
    }

    // The one that always runs right after it and is reached no other way, or -1.
    private static int After(ImmutableArray<CilInstruction> code, IReadOnlySet<int> entries, int index)
    {
        while (index >= 0 && ++index < code.Length && !entries.Contains(code[index].Offset))
        {
            if (code[index].Operation != CilOperation.Nop) return index;
        }
        return -1;
    }
}
