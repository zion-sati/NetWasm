// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface IFreeLabelFinder
{
    // A label that is no block of the graph and that nothing in the sequence is named for.
    int Find(ControlFlowGraph graph, StructuredSequenceDraft sequence);
}
