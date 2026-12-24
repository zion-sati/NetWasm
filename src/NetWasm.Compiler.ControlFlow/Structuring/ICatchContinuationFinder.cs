// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface ICatchContinuationFinder
{
    // The blocks the region's handler leaves to.
    IEnumerable<int> Find(ControlFlowGraph graph, CilExceptionRegion region);
}
