// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal interface ICounterIncrementChecker
{
    // Whether the increment `counter = counter + 1` ends the body, right before the test.
    bool Check(ImmutableArray<CilInstruction> instructions, int jump, int condition, int counter);
}
