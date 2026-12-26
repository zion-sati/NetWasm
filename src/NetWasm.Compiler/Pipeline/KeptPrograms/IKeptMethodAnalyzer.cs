// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Reads and analyzes one method no edit changed, alone, as the compile that kept it left it.</summary>
internal interface IKeptMethodAnalyzer
{
    // The body the analysis rewrote, or null for a method it left as it is written.
    ValidatedControlFlowGraph Analyze(MethodInstanceModel method, CilMethodBody? rewritten);
}
