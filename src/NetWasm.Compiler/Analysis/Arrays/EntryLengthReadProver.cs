// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IEntryLengthReadProver
{
    // Whether a loop entered at its condition reads the array's length there before anything that has an effect.
    bool Proves(ImmutableArray<CilInstruction> instructions, int entry, int back, (bool Argument, int Index) variable);
}

// From the entry, only loads of locals, arguments and int constants come before `ldloc` or `ldarg` of the
// variable and then `ldlen`: a null array throws there, before any effect, as a data reference taken just before
// the loop would.
internal sealed class EntryLengthReadProver : IEntryLengthReadProver
{
    public bool Proves(ImmutableArray<CilInstruction> instructions, int entry, int back, (bool Argument, int Index) variable)
    {
        for (var index = entry; index < back; index++)
        {
            var instruction = instructions[index];
            if (instruction is { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var slot } } &&
                (instruction.Operation == CilOperation.LoadArgument, slot) == variable &&
                instructions[index + 1].Operation == CilOperation.LoadArrayLength)
            {
                return true;
            }
            if (instruction.Operation is not (CilOperation.Nop or CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32))
            {
                return false;
            }
        }
        return false;
    }
}
