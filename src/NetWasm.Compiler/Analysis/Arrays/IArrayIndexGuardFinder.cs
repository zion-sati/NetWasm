// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IArrayIndexGuardFinder
{
    // The guard each of the reached blocks gives, by block index; a block whose branch gives none is left out.
    IReadOnlyDictionary<int, ArrayIndexGuard> Find(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached);
}
