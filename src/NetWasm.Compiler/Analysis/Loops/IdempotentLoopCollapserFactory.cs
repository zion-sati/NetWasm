// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.IdempotentLoops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class IdempotentLoopCollapserFactory
{
    public static IIdempotentLoopCollapser Create(
        IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IRuntimeIntrinsicRegistry intrinsics, bool enabled)
    {
        var operands = new BlockWriteOperandReader(intrinsics);
        return new IdempotentLoopCollapser(graphs, stacks, operands, new ConstantCountedLoopReader(), new LoopEntryDecider(),
            new CounterUseDecider(), new BlockWriteEffectReader(operands, new AddressedLocalTracer()), new RepeatedReadDecider(),
            new RepeatedWriteDecider(), enabled);
    }
}
