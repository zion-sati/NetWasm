// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeBlockRunner
{
    // The block's instructions from its entry state, recording the stacks asked for, and the states it leaves on
    // each edge out; an edge whose branch cannot go that way leaves none.
    IEnumerable<(int Successor, RangeState State)> Run(BasicBlock block, RangeState entry, RangeRunRequest request);
}
