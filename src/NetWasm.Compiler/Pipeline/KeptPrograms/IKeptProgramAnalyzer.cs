// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// The program after an edit, from the one the last compile analyzed: only the edited methods are analyzed, where what they
/// add to the program is what they added before, apart from strings.
/// </summary>
internal interface IKeptProgramAnalyzer
{
    CutoffFinding<ReachableProgram> Analyze(EarlyCutoffRequest request);
}
