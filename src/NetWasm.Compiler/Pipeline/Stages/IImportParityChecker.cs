// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IImportParityChecker
{
    // Where the options ask for it, checks that an unoptimized compile reaches the host imports an optimized one does.
    void Check(CompilationRun run, ProgramMetadata metadata, ReachableProgram program);
}
