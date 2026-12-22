// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface ISidecarPlanner
{
    PlannedSidecars Plan(MetadataCompilationSnapshot metadata, ProgramMetadataServices services, ReachableProgram program,
        ManagedLayoutSnapshot layouts, CompilerOptions options);
}
