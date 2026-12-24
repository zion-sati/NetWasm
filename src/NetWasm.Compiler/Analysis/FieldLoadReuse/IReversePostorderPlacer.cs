// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IReversePostorderPlacer
{
    // Each block's place in the reverse postorder of a walk over normal edges from the roots, which reaches every
    // reachable block.
    int[] Place(ControlFlowGraph graph, IReadOnlyList<int> roots);
}
