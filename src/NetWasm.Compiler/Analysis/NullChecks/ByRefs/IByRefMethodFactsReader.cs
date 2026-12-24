// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IByRefMethodFactsReader
{
    // What the planned blocks' instructions say of the method.
    ByRefMethodFacts Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> planned);
}
