// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Quotients;

// The remainders that a division of the same operands comes before on every path, in the order the blocks run through them.
internal interface IReusableRemainderFinder
{
    IReadOnlyCollection<int> Find(ControlFlowGraph graph, QuotientCandidates candidates);
}
