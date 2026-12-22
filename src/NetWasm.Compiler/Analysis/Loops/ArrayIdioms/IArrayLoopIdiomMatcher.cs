// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface IArrayLoopIdiomMatcher
{
    // The call for the loop whose entry jump is at jump and whose test starts at condition, when its body is one array
    // store and the increment of a counter that its test compares with a bound.
    IdiomCall? Match(ImmutableArray<CilInstruction> instructions, int jump, int condition, LoopFacts facts);
}
