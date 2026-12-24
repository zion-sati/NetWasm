// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IInteropManifestStage
{
    HostInteropManifest Build(CompilationRun run, ReachableProgram program, CompilationPreparation prepared, CompilationLayouts layouts,
        CompilationEmission emitted);
}
