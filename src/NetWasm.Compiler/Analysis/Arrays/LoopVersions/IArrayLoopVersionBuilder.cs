// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface IArrayLoopVersionBuilder
{
    // The version of the loop that proves the checks: its ranges in a fixed order, and, where reads can skip their null
    // checks, what the test also proves of them.
    ArrayLoopVersion Build(
        ValidatedControlFlowGraph controlFlow,
        ArrayLoopInduction loop,
        LoopCheckSet checks,
        ImmutableArray<int> entries,
        LoopChanges changes);
}
