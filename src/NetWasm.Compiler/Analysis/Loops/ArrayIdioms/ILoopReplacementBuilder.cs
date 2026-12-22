// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ILoopReplacementBuilder
{
    // The instructions that take the place of the loop's: the call goes ahead of its entry jump and, where nothing else
    // enters the test, the test goes and the entry jump becomes `if (j >= end) leave`, so the body runs once and carries on
    // past the loop. Where another branch enters the test, the loop stays after the call.
    IReadOnlyList<LoopReplacement> Build(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, int> entries,
        int jump,
        int condition,
        IdiomCall call);
}
