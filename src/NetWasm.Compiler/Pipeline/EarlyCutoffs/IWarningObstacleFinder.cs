// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Finds a method that an edit compiles again whose warnings may not be those the last compile told, which a build that is served from it repeats.</summary>
internal interface IWarningObstacleFinder
{
    string? Find(EditedMethods analyzed, ImmutableArray<ProgramWarning> kept, CompilationInputChanges changes, ISymbolFormatter symbols,
        CompilationPreparation preparation);
}
