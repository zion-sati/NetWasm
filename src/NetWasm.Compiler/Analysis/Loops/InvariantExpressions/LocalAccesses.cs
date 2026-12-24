// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// The first and last instruction that reads, writes or takes the address of each local, so a run can tell in
// constant time that nothing outside it touches a local.
internal sealed class LocalAccesses
{
    private readonly int[] _first;
    private readonly int[] _last;

    private LocalAccesses(int[] first, int[] last) => (_first, _last) = (first, last);

    internal static LocalAccesses Of(ImmutableArray<CilInstruction> instructions, int locals)
    {
        var first = Enumerable.Repeat(int.MaxValue, locals).ToArray();
        var last = Enumerable.Repeat(-1, locals).ToArray();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is
                {
                    Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } && (uint)local < (uint)locals)
            {
                first[local] = Math.Min(first[local], index);
                last[local] = index;
            }
        }
        return new LocalAccesses(first, last);
    }

    // The run's temporaries are locals its stores name, which reading the run checked are the method's.
    private bool Within(int local, int first, int last) =>
        _first[local] >= first && _last[local] < last;

    // Every temporary the run writes is written before it is read on each path
    // (checked as the run is read) and touched nowhere else in the method.
    internal bool Holds(ImmutableArray<CilInstruction> instructions, int first, int last)
    {
        for (var index = first; index < last; index++)
        {
            if (instructions[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
                !Within(local, first, last))
            {
                return false;
            }
        }
        return true;
    }
}
