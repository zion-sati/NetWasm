// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.FastEdits.Compilation;

/// <summary>A project whose generators have run.</summary>
/// <param name="Compilation">The sources and the generated files.</param>
/// <param name="Diagnostics">What the generators report.</param>
internal sealed record GeneratedProject(
    LoadedProject Project,
    CSharpCompilation Compilation,
    ImmutableArray<SyntaxTree> Generated,
    ImmutableArray<Diagnostic> Diagnostics);
