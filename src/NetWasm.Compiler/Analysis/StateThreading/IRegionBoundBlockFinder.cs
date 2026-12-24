// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IRegionBoundBlockFinder
{
    // For each block, whether a protected region keeps it where it is.
    ImmutableArray<bool> Find(ControlFlowGraph graph);
}
