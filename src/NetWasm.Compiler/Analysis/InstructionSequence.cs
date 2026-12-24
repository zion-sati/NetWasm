// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A body's instructions read in order with nops left out: a nop changes no value, so the rules that read the
// instructions next to one another look past them.
internal sealed record InstructionSequence(ImmutableArray<CilInstruction> Instructions)
{
    // The instruction before index, past any nops, or one before first when there is none from first on.
    public int Previous(int index, int first)
    {
        do index--;
        while (index >= first && Instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    // The instruction before index, past any nops, or -1 when there is none.
    public int Previous(int index) => Previous(index, 0);

    // The instruction after index, past any nops, or last when there is none before it.
    public int Next(int index, int last)
    {
        do index++;
        while (index < last && Instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    // The instruction after index, past any nops, or the count of instructions when there is none.
    public int Next(int index) => Next(index, Instructions.Length);
}
