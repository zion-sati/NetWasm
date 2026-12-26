// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateDestinationResolver
{
    // For each point, the one whose code runs when control goes to it.
    IReadOnlyDictionary<StatePoint, StatePoint> Resolve(ControlFlowGraph graph, StatePaths paths);
}
