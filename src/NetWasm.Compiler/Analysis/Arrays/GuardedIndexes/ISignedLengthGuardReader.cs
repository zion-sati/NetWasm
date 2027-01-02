// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal interface ISignedLengthGuardReader
{
    ImmutableArray<SignedLengthGuard> Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached);
}
