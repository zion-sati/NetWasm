// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NetWasm.FastEdits.Compilation;

/// <summary>What the C# compiler of a build works with, loaded. An edit makes a new one that shares everything it did not change.</summary>
/// <remarks>
/// Only C# sources can be replaced or added. All else is read once and stays so, whatever happens to the files since: references, generators,
/// analyzers, their configuration and additional files. Whoever changes one of them gets a normal build, and a project that is
/// loaded again.
/// </remarks>
/// <param name="Arguments">The build's own arguments.</param>
/// <param name="Folder">Where the build ran the C# compiler.</param>
/// <param name="Sources">The compilation without what generators add.</param>
/// <param name="Generators">With what they did for the sources so far, so that they do only what an edit changes.</param>
/// <param name="UnusedGenerators">The same generators, which have done nothing yet.</param>
/// <param name="AnalyzerOptions">The additional files and the analyzers' configuration.</param>
/// <param name="Configuration">What <see cref="AnalyzerOptions"/> were read from.</param>
internal sealed record LoadedProject(
    CSharpCommandLineArguments Arguments,
    string Folder,
    CSharpCompilation Sources,
    GeneratorDriver Generators,
    GeneratorDriver UnusedGenerators,
    ImmutableArray<DiagnosticAnalyzer> Analyzers,
    AnalyzerOptions AnalyzerOptions,
    AnalyzerConfigSet Configuration);
