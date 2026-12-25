// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningProgramReader
{
    // The program the last compile left running, for an ordinary compile to take its place, or why it must start again.
    CutoffFinding<RunningProgram> Read(EarlyCutoffRequest request);
}
