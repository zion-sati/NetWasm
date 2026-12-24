// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IWrittenSlotFinder
{
    // The locals and arguments an instruction range stores to or takes the address of, as (is an argument, index).
    HashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions, int start, int end);
}

// A slot whose address is taken counts as written: whatever holds the address may store through it.
internal sealed class WrittenSlotFinder : IWrittenSlotFinder
{
    public HashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions, int start, int end)
    {
        var written = new HashSet<(bool, int)>();
        for (var index = start; index <= end; index++)
        {
            switch (instructions[index])
            {
                case { Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var local } }:
                    written.Add((false, local));
                    break;
                case { Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var argument } }:
                    written.Add((true, argument));
                    break;
            }
        }
        return written;
    }
}
