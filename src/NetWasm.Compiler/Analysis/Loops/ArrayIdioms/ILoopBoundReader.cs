// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ILoopBoundReader
{
    // The test's bound, as instructions that push end, and the index of its branch back to the body, when the
    // instructions from bound are one of the tests the rewrite takes.
    LoopTest? Read(ImmutableArray<CilInstruction> instructions, int bound, int counter);
}
