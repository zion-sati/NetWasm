// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Core;

// An instruction's index in its body by a binary search: a body's instructions are in increasing offset order and an
// offset is part of an instruction's identity. A scan for each lookup made a method of N lookups cost N squared.
public static class CilInstructionIndex
{
    // The index, or -1 where the body holds no instruction at that offset or a different one there.
    public static int Find(ImmutableArray<CilInstruction> instructions, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var index = At(instructions, instruction.Offset);
        return index < instructions.Length && instructions[index] == instruction ? index : -1;
    }

    // The index of the first instruction that starts at the offset or after it.
    public static int At(ImmutableArray<CilInstruction> instructions, int offset)
    {
        var low = 0;
        var high = instructions.Length;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    // The index of an instruction the caller took from the body itself.
    public static int Of(ImmutableArray<CilInstruction> instructions, CilInstruction instruction) =>
        Find(instructions, instruction) is var index and >= 0
            ? index
            : throw new InvalidOperationException($"IL_{instruction.Offset:x4} ({instruction.Operation}) is not an instruction of the body.");
}
