// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>The program's metadata, how its symbols read, and the inputs a last compile's results may serve.</summary>
internal sealed class ProgramMetadata(MetadataCompilationSnapshot snapshot, ISymbolFormatter symbols, CompilationInputObservation? inputs)
{
    public MetadataCompilationSnapshot Snapshot { get; } = snapshot;
    public ISymbolFormatter Symbols { get; } = symbols;
    public CompilationInputObservation? Inputs { get; } = inputs;
}
