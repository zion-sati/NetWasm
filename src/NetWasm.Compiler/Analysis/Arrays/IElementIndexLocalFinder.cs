// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface IElementIndexLocalFinder
{
    // The local each element access's index is, by the access's offset: where an ldloc pushed the index, directly or
    // through a loop version's InBoundsIndex mark. An access whose index anything else computes has no entry.
    IReadOnlyDictionary<int, int> Find(ValidatedControlFlowGraph controlFlow);
}
