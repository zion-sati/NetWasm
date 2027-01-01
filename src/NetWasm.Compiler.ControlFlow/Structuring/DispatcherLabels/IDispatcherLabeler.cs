// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface IDispatcherLabeler
{
    // The sequence with every dispatcher in it that labeled blocks and loops can lay out (ILabeledDispatcherBuilder) laid
    // out so; the others stay as they are.
    StructuredSequenceDraft Label(ValidatedControlFlowGraph validated, StructuredSequenceDraft sequence);
}
