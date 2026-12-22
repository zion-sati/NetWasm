// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredBlockRangeMatcher : IStructuredBlockRangeMatcher
{
    public void Match(StructuredBlockDefinition block, CilInstruction? exitInstruction, StructuredSourceIndex index)
    {
        // The offsets ascend, so a block's source range is found by search, not by a scan of the method per block.
        var first = FirstAtOrAfter(index.Offsets, block.StartOffset);
        var sourceBlock = index.Instructions.AsSpan(first, Math.Max(0, FirstAtOrAfter(index.Offsets, block.EndOffset) - first));
        CilInstruction[] represented = exitInstruction is null
            ? block.Instructions.ToArray()
            : [.. block.Instructions, exitInstruction];
        if (block.EndOffset <= block.StartOffset || !sourceBlock.SequenceEqual(represented))
        {
            throw new InvalidOperationException(
                "A structured block does not exactly represent its source instruction range.");
        }
    }

    // The index of the first offset at or after the given one.
    private static int FirstAtOrAfter(ImmutableArray<int> offsets, int offset)
    {
        var position = offsets.BinarySearch(offset);
        return position >= 0 ? position : ~position;
    }
}
