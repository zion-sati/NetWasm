// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationRootMapStage
{
    // The program with its methods' root maps; the last compile's units serve those they hold.
    ReachableProgram Map(CompilationRun run, MetadataCompilationSnapshot metadata, CompilationLayouts layouts, ReachableProgram program,
        IdleTargetPolicy idleTargets, CompiledUnitState? units);
}
