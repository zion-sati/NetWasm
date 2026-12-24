// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The if a conditional block becomes. Building it claims the block's body, the first if of the block being its original.
internal interface IConditionalDraftBuilder
{
    StructuredIfDraft Build(
        ControlFlowStructuringState state,
        BasicBlock block,
        StructuredSequenceDraft whenTrue,
        StructuredSequenceDraft whenFalse);
}
