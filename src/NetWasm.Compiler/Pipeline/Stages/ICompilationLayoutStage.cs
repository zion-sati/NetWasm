// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface ICompilationLayoutStage
{
    CompilationLayouts Compile(CompilationRun run, MetadataCompilationSnapshot metadata, ReachableProgram program);
}
