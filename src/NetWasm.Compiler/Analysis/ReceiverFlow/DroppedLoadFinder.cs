// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Loads through an address whose value the next instruction drops: a dereference kept only for its null check, as
// Roslyn's InlineArrayAsSpan and InlineArrayAsReadOnlySpan begin (ldarg.0; ldind.u1; pop). What such a load reads goes
// nowhere, so its memory is not read as the loaded type; an inline array of references probed as a byte would
// otherwise give the data references location its elements (RECEIVER_TYPE_FLOW_DESIGN.md, 11.6).
internal sealed class DroppedLoadFinder : IDroppedLoadFinder
{
    public HashSet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var dropped = new HashSet<int>();
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.LoadObject && instructions[index + 1].Operation == CilOperation.Pop)
                dropped.Add(instructions[index].Offset);
        }
        return dropped;
    }
}
