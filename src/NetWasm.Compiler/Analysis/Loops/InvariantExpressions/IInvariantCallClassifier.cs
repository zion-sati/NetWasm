// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal interface IInvariantCallClassifier
{
    // Whether the call at index of a run from first gives the same value each time and cannot throw.
    bool IsInvariant(ImmutableArray<CilInstruction> instructions, int first, int index, MethodInstanceModel method);
}
