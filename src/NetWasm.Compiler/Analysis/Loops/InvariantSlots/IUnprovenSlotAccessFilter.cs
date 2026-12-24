// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface IUnprovenSlotAccessFilter
{
    // Removes the accesses the proofs already prove; they need no test.
    void Filter(ValidatedControlFlowGraph controlFlow, List<CheckedSlotAccess> accesses);
}
