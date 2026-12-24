// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IEmittedProgramReportStage
{
    // Writes what the compile was asked to report of the program and the module it emitted.
    void Write(CompilationRun run, MetadataCompilationSnapshot metadata, ReachableProgram program, CompilationEmission emitted,
        CompilationLayouts layouts, MethodDefinitionModel? entryPoint);
}
