// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

internal interface ILoopStableLocalDecider
{
    // Whether the local holds one value from before the preheader's jump until the loop ends.
    bool IsStable(int local, LocalStoreSites sites, ImmutableHashSet<int> loop, BasicBlock preheader);
}
