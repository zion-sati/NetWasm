// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// What copying a loop costs is the code it emits: a nop emits nothing, and inlining leaves many (upstream's unrolled
// three-value search spans 285 instructions, 189 of them code), so a versioner's copy budget counts the rest.
internal static class LoopCopyCost
{
    // The instructions before each index that are not nops, with one entry past the end, so the cost of the loop from
    // head to back is before[back + 1] - before[head] for each loop a pass asks about, counted once per body.
    public static int[] EmittedBefore(ImmutableArray<CilInstruction> instructions)
    {
        var before = new int[instructions.Length + 1];
        for (var index = 0; index < instructions.Length; index++)
        {
            before[index + 1] = before[index] + (instructions[index].Operation == CilOperation.Nop ? 0 : 1);
        }
        return before;
    }
}
