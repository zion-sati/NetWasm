// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IContinuationCodeFinder
{
    // The allowed blocks that run after the entries.
    ImmutableHashSet<int> Find(ControlFlowStructuringState state, IEnumerable<int> entries, ImmutableHashSet<int> allowed);
}
