// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface ICounterInitialValueReader
{
    // The constant the counter holds at the jump into the loop: `ldc.i4 C; stloc i` before it, with C not negative and
    // nothing between them that branches or that a branch reaches; null otherwise.
    int? Read(ImmutableArray<CilInstruction> instructions, int jump, int counter, HashSet<int> targets);
}
