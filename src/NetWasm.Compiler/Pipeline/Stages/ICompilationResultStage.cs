// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationResultStage
{
    // The compile's result, its module bound to the symbols sidecars it names.
    CompilationResult Project(CompilationRun run, ReachableProgram program, CompilationLayouts layouts, EmittedCompilation emitted,
        HostInteropManifest manifest);
}
