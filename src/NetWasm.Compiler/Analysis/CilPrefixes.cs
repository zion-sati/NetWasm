// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An instruction's prefixes (constrained., readonly., volatile., unaligned.) belong to it: nothing may come between
// them, so the values it takes are pushed, and anything done to them happens, before its first prefix.
internal static class CilPrefixes
{
    // The index of the instruction's first prefix, or its own without one.
    internal static int FirstOf(ImmutableArray<CilInstruction> instructions, int index)
    {
        while (index > 0 && instructions[index - 1].Operation is CilOperation.Constrained or CilOperation.Readonly or
            CilOperation.Volatile or CilOperation.Unaligned)
        {
            index--;
        }
        return index;
    }

    // Whether the call passes its receiver by address, for whatever type the receiver has.
    internal static bool IsConstrained(ImmutableArray<CilInstruction> instructions, int index) =>
        index > 0 && instructions[index - 1].Operation == CilOperation.Constrained;

    // Whether nothing before the call belongs to it: no prefix, and no request that is for this call alone. Only such a call may
    // be opened or replaced by other instructions.
    internal static bool StandsAlone(ImmutableArray<CilInstruction> instructions, int index) =>
        FirstOf(instructions, index) == index && !(index > 0 && RuntimeAsyncVirtualRequest.Is(instructions[index - 1]));
}
