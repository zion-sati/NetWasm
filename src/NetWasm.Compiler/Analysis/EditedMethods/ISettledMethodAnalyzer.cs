// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Analyzes a method alone, with every step of a full compile that changes its body.</summary>
internal interface ISettledMethodAnalyzer
{
    SettledMethod Analyze(MethodInstanceModel method, EditedProgram program);
}
