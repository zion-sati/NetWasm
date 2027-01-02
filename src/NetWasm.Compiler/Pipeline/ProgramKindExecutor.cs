// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline;

// Gives each program to the pipeline that compiles its kind. Nothing after this asks which kind it is.
internal sealed class ProgramKindExecutor(ICompilationPipelineExecutor ordinary, ICompilationPipelineExecutor barebones) : ICompilationPipelineExecutor
{
    private readonly ICompilationPipelineExecutor _ordinary = ordinary ?? throw new ArgumentNullException(nameof(ordinary));
    private readonly ICompilationPipelineExecutor _barebones = barebones ?? throw new ArgumentNullException(nameof(barebones));

    public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        return (options.Barebones ? _barebones : _ordinary).Execute(options, serveFromLastCompile);
    }
}
