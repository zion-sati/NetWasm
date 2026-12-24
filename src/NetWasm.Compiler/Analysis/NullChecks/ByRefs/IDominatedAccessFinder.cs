// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IDominatedAccessFinder
{
    // The accesses the blocks left unproven whose slots hold non-null addresses where their block starts, by offset.
    IEnumerable<int> Find(ControlFlowGraph graph, ByRefMethodFacts facts, ByRefEvidence evidence);
}
