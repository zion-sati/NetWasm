// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IProgramMetadataStage
{
    // Checks the metadata the compile loaded and detects what changed since the last compile.
    ProgramMetadata Read(CompilationRun run, MetadataCompilationSnapshot metadata, LastCompilationInputs? last);
}
