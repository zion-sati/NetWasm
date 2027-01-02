// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface ILabeledDispatcherBuilder
{
    // The dispatcher's blocks and exits laid out with labeled blocks and loops, or null where they can't be.
    StructuredLabeledBlockDraft? Build(ValidatedControlFlowGraph validated, StructuredDispatcherDraft dispatcher);
}
