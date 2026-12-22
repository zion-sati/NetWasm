// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface ICounterUseDecider
{
    // Whether the counter is set before the jump, then read and written only by the test and the increment.
    bool IsUsedOnlyToCount(ImmutableArray<CilInstruction> instructions, ConstantCountedLoop loop);
}
