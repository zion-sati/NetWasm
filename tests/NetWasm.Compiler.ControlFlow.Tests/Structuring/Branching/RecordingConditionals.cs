// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.Branching;

// Builds each if, recording the order of their blocks.
internal sealed class RecordingConditionals : IConditionalDraftBuilder
{
    public List<int> Blocks { get; } = [];

    public StructuredIfDraft Build(ControlFlowStructuringState state, BasicBlock block, StructuredSequenceDraft whenTrue,
        StructuredSequenceDraft whenFalse)
    {
        Blocks.Add(block.Index);
        return new(block, whenTrue, whenFalse);
    }
}
