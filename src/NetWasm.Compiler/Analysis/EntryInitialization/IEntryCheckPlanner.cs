// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

internal interface IEntryCheckPlanner
{
    // The accesses whose checks move to the method's entry, in the order they would have run. Each joins the checked
    // owners.
    IReadOnlyList<CilInstruction> Plan(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state);
}
