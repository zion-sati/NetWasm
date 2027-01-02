// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// A last compile whose stack-trace symbols are numbered for the current sources: the program they make,
/// the methods edited, and the assemblies whose files changed.
/// </summary>
internal sealed record SymbolNumberingRequest(
    KeptCompilation Kept,
    MetadataCompilationSnapshot Metadata,
    CompilerOptions Options,
    IReadOnlyCollection<EntityKey> Edited,
    CompilationInputChanges Changes)
{
    // The methods of the edit the last full compile did not have; no other build than a hot-reload one has any.
    public IReadOnlyCollection<CompiledMethodKey> Appended { get; init; } = [];
}
