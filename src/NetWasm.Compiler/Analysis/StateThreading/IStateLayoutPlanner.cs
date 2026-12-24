// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateLayoutPlanner
{
    // The places of the threaded code, in order: every block's, and those after them.
    ImmutableArray<StatePlace> Plan(ControlFlowGraph graph, StatePaths paths, IReadOnlyDictionary<StatePoint, StatePoint> destinations);
}
