// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class StructuredSequenceStepChain(
    ImmutableArray<IStructuredSequenceStepExecutor> steps) : IStructuredSequenceStepExecutor
{
    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions)
    {
        foreach (var step in steps)
        {
            yield return HeapCall.Call(step.Structure(
                structuredControlFlowBuilder,
                state,
                currentBlockOffset,
                stop,
                allowed,
                path,
                regions));
            var result = state.Returned<StructuredSequenceStepResult>();
            if (result.Disposition != StructuredSequenceStepDisposition.NotHandled)
            {
                yield return HeapCall.Return<object?>(result);
                yield break;
            }
        }

        yield return HeapCall.Return<object?>(new StructuredSequenceStepResult(
            StructuredSequenceStepDisposition.NotHandled,
            currentBlockOffset));
    }
}
