// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IKnownLengthAnalyzer
{
    // The values of a body's instructions, its locals followed through their stores and String.Length read off a
    // literal.
    KnownLengths Analyze(CilMethodBody body, ControlFlowGraph graph);
}
