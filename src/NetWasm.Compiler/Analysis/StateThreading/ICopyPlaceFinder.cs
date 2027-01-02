// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface ICopyPlaceFinder
{
    // For each block, the one its copies follow, which is in the same protected blocks, filters and handlers, or null for a
    // block in none, whose copies follow the method's code.
    ImmutableArray<int?> Find(ControlFlowGraph graph);
}
