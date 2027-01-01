// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>
/// Analyzes a method whose comparisons with typeof are all decided: the ones that can't be true are gone from its body, and the code
/// behind each of the others is the method's as any other code of it.
/// </summary>
internal interface IDecidedCodeAnalyzer
{
    ReachableMethodAnalysis Analyze(MethodInstanceModel method, CilMethodBody body);
}
