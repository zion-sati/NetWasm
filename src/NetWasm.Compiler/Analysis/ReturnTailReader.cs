// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A ret, or a load of a local, an argument or a constant and a ret: as short as the branch to it, so a copy of code that would
// go there ends in a return of its own. Two ways to one return meet there, which structured control flow has no form for where
// one of them comes from a protected block's continuation.
internal sealed class ReturnTailReader : IReturnTailReader
{
    public ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> instructions, int index)
    {
        while (index < instructions.Length && instructions[index].Operation == CilOperation.Nop) index++;
        if (index == instructions.Length) return [];
        if (instructions[index].Operation == CilOperation.Return) return [instructions[index]];
        return index + 1 < instructions.Length && instructions[index + 1].Operation == CilOperation.Return &&
            instructions[index].Operation is CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadInt32 or
                CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull
            ? [instructions[index], instructions[index + 1]]
            : [];
    }
}
