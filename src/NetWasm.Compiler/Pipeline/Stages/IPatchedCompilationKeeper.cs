// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal interface IPatchedCompilationKeeper
{
    // The module the early cutoff patched, with the facts the last compile kept, once the
    // patched compile is kept in its place; null when the cutoff declined.
    ModuleCompilationResult? Keep(CompilerOptions options, MetadataCompilationSnapshot metadata, CompilationInputObservation inputs,
        EarlyCutoffEmission served);
}
