// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Where the code after a protected block goes on when a catch ran: the targets of the leaves in the catch that leave it.
// A finally or fault handler goes on where the code it interrupted was going, so it has none of its own.
internal sealed class CatchContinuationFinder : ICatchContinuationFinder
{
    public IEnumerable<int> Find(ControlFlowGraph graph, CilExceptionRegion region)
    {
        if (region.Kind is not (CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter)) return [];
        var handlerEnd = checked(region.HandlerOffset + region.HandlerLength);
        return graph.RegionBlocks.BlocksFrom(region.HandlerOffset, region.HandlerLength)
            .Where(graph.ReachableBlocks.Contains)
            .Select(block => graph.GetBlock(block).Terminator)
            .Where(terminator => terminator.Operation == CilOperation.Leave)
            .Select(terminator => ((CilOperand.BranchTarget)terminator.Operand).Offset)
            .Where(offset => offset < region.HandlerOffset || offset >= handlerEnd)
            .Select(offset => graph.GetBlockAtOffset(offset).Index);
    }
}
