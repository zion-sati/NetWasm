// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ILoopStartReader
{
    // The counter's first value, when the loop's `ldc K; stloc j; br test` sets it to a constant and nothing else enters
    // there.
    int? Read(ImmutableArray<CilInstruction> instructions, int jump, int counter, LoopFacts facts);
}
