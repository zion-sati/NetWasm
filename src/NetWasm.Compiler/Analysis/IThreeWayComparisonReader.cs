// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IThreeWayComparisonReader
{
    // The three-way comparisons of one shape that a body's instructions compute, each by the index of the instruction
    // it ends at. validated gives the body's validated graph, for a reader that needs facts beyond the instructions; it
    // is built once, when first asked for.
    IEnumerable<KeyValuePair<int, ThreeWayComparison>> Read(
        ImmutableArray<CilInstruction> instructions,
        Func<ValidatedControlFlowGraph> validated);
}
