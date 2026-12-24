// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal sealed class ManagedAggregateBlockExitTransfer(IManagedAggregateRootObligationRecorder rootObligations)
    : IManagedAggregateBlockExitTransfer
{
    private readonly IManagedAggregateRootObligationRecorder _rootObligations = rootObligations ??
        throw new ArgumentNullException(nameof(rootObligations));

    public void Apply(
        StructuredMethod method,
        StructuredBlockDefinition block,
        List<ManagedAggregateAddressOrigins> stack,
        ImmutableArray<ManagedAggregateAddressOrigins>.Builder locals,
        ManagedAggregateAnalysisSession session)
    {
        if (block.Exit.GetOffset() is { } offset)
        {
            _rootObligations.Record(offset, stack, locals, session);
        }

        var successors = block.Exit.GetSuccessors();
        var outgoingCount = successors.IsEmpty
            ? 0
            : method.Blocks[successors[0]].EntryStack.Length;
        var consumed = stack.Count - outgoingCount;
        if (consumed < 0)
        {
            throw new InvalidOperationException(
                "Aggregate value analysis encountered an invalid structured exit stack.");
        }
        session.RejectConsumed(stack, consumed);
        stack.RemoveRange(outgoingCount, consumed);
    }
}
