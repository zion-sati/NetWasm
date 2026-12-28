// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A new object may go through a local and have values stored in its fields first, as an iterator keeps its method's arguments:
// each store is `dup; ldarg; stfld`, or the same with loads of the locals that hold the object and the value. Such a store
// writes only that object, and what it stores is another value, whose load can't throw.
internal sealed class FilledObjectFinder : IFilledObjectFinder
{
    private const int StoreLength = 3;

    public int Find(IReadOnlyList<CilInstruction> instructions, int last)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        var made = last;
        while (made >= StoreLength && IsStore(instructions, made)) made -= StoreLength;
        var filled = made;
        CilOperand? holder = null;
        if (made >= 2 && instructions[made].Operation == CilOperation.LoadLocal && instructions[made - 1].Operation == CilOperation.StoreLocal &&
            instructions[made].Operand == instructions[made - 1].Operand)
        {
            holder = instructions[made].Operand;
            made -= 2;
        }

        for (var store = filled + StoreLength; store <= last; store += StoreLength)
        {
            if (instructions[store - 2].Operation == CilOperation.LoadLocal && instructions[store - 2].Operand != holder) return last;
            if (instructions[store - 1].Operation == CilOperation.LoadLocal && instructions[store - 1].Operand == holder) return last;
        }

        return made;
    }

    private static bool IsStore(IReadOnlyList<CilInstruction> instructions, int at) =>
        instructions[at].Operation == CilOperation.StoreField &&
        instructions[at - 1].Operation is CilOperation.LoadArgument or CilOperation.LoadLocal &&
        instructions[at - 2].Operation is CilOperation.Duplicate or CilOperation.LoadLocal;
}
