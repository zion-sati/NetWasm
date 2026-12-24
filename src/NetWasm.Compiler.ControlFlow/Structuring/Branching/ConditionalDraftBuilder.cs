// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class ConditionalDraftBuilder : IConditionalDraftBuilder
{
    public StructuredIfDraft Build(
        ControlFlowStructuringState state,
        BasicBlock block,
        StructuredSequenceDraft whenTrue,
        StructuredSequenceDraft whenFalse)
    {
        var isOriginal = state.ClaimedBlockBodies.Add(block.Index);
        if (state.BoundaryOwnedBlocks.Contains(block.Index))
        {
            state.BoundaryClaimedBlockBodies.Add(block.Index);
        }
        return new StructuredIfDraft(block, whenTrue, whenFalse)
        {
            IsOriginal = isOriginal,
        };
    }
}
