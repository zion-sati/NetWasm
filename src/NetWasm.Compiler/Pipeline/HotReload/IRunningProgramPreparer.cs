// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningProgramPreparer
{
    // The preparation of an ordinary compile whose program takes the running one's place, or why it must start again.
    CutoffFinding<CompilationPreparation> Prepare(EarlyCutoffRequest request);
}
