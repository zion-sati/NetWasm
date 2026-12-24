// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

internal interface IConstantCountedLoopReader
{
    // The loop whose entry jump is at `jump`, which certainly runs its body and whose counter cannot overflow, or null.
    // `indices` gives an instruction's index by its offset.
    ConstantCountedLoop? Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int jump);
}
