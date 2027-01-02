// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>One compile as its stages run: its options, what it measures, and what its failure's report names.</summary>
internal sealed class CompilationRun(CompilerOptions options, CompilationMetricsRequest? metrics)
{
    public CompilerOptions Options { get; } = options ?? throw new ArgumentNullException(nameof(options));

    public CompilationMetricsRequest? Metrics { get; } = metrics;

    // The stage a failure is reported at.
    public string Stage { get; set; } = "initialization";

    public IReadOnlyDictionary<string, ImmutableStack<CompilerDependencyStep>> TypeDependencyPaths { get; set; } =
        ImmutableDictionary<string, ImmutableStack<CompilerDependencyStep>>.Empty;

    // The program started from the last compile's, so what only a whole analysis decides shows later, as an obstacle.
    public bool StartsFromKeptProgram { get; set; }

    // A program that started so met an obstacle.
    public bool AnalyzesEveryMethod { get; set; }

    // How the program was analyzed, for the account kept with the inputs.
    public string AnalysisAccount { get; set; } = "";

    public ImmutableArray<CompilationAssemblySource> AssemblySources { get; set; } = [];
}
