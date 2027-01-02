// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;

namespace NetWasm.Compiler.EntryPoints;

internal interface IUnusedEventLoopRemover
{
    // The preparation without the event loop's exports where the analyzed program never schedules work.
    CompilationPreparation Remove(CompilationPreparation preparation, MetadataCompilationSnapshot metadata, ReachableProgram program);
}
