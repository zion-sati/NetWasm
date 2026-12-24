// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal interface IGuardTestFinder
{
    // The blocks whose only way in is a test's non-zero edge, by the slot the test found non-zero, where none of the
    // blocks they dominate stores to that slot.
    Dictionary<int, Slot> Find(
        ControlFlowGraph graph, DominatorTree tree, DominatorNumbering numbering, Dictionary<Slot, List<int>?> stores);
}
