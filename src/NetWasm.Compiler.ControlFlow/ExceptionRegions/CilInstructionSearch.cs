// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// Binary searches over a method's instructions, whose offsets increase.
internal static class CilInstructionSearch
{
    public static int FirstAtOrAfter(ReadOnlySpan<CilInstruction> instructions, int offset)
    {
        var low = 0;
        var high = instructions.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
