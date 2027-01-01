// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal interface IDispatcherRangeFinder
{
    // The blocks the dispatcher lays out, with the code of its exits that go back into it, and the exits that end them.
    // Null where that needs a dispatcher.
    StructuringRange? Find(ControlFlowGraph graph, StructuredDispatcherDraft dispatcher);
}
