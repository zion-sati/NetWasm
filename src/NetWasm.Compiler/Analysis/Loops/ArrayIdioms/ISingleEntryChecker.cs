// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ISingleEntryChecker
{
    // Whether the test, from its first instruction to its branch, is entered by the entry jump alone, so it can go.
    bool Check(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> entries, int condition, int branch);
}
