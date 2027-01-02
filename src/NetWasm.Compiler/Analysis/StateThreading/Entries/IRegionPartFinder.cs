// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IRegionPartFinder
{
    // The parts these blocks of a protected block fall into, each entered at one block alone, which no other of the blocks
    // dominates. In the method's order of those; a block nothing reaches is in none.
    ImmutableArray<RegionPart> Find(ControlFlowGraph graph, IReadOnlySet<int> blocks);
}
