// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IRegionEntrySplitPlanner
{
    // The fault regions that begin with a choice between places in them, taken apart there, the innermost first. Only a fault
    // handler can serve several protected blocks: a finally's runs when the block is left too.
    IEnumerable<RegionSplit> Plan(ControlFlowGraph graph);
}
