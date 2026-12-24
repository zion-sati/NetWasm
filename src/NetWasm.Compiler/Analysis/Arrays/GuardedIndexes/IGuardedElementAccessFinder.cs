// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface IGuardedElementAccessFinder
{
    // The element accesses a guard on every path to them keeps within their arrays' bounds, of those not proven already.
    ImmutableArray<GuardedElementAccess> Find(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> proven);
}
