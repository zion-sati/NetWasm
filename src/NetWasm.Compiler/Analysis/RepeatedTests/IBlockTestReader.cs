// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

internal interface IBlockTestReader
{
    // The tests of locals, arguments and integer constants the graph's reachable blocks end in, by block.
    IReadOnlyDictionary<int, BlockTest> Read(ValidatedControlFlowGraph graph);
}
