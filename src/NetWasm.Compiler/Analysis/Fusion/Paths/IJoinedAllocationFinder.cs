// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal interface IJoinedAllocationFinder
{
    // The joins that one path brings a new object to, which locals can replace, and the others something else.
    ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated);
}
