// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>Counts what a run made, for its metrics.</summary>
internal interface ICompilationRunCounter
{
    void Count(CompilationRun run, string counter, long value);
}
