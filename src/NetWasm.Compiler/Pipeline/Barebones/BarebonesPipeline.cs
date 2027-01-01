// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Compiles barebones programs, with the compiler's own services but for those that UseBarebonesPipeline replaces. They are made
// at the first such program.
internal sealed class BarebonesPipeline : ICompilationPipelineExecutor, IDisposable
{
    private readonly Lazy<ComposedPipeline> _pipeline;

    public BarebonesPipeline(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _pipeline = new(services.ComposeBarebonesPipeline);
    }

    // Without compiled units: an edit that adds a construct such a program may not use must reach the check of the whole program,
    // which a module patched from the last compile's skips.
    public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        return _pipeline.Value.Execute(options with { CompiledUnits = false }, serveFromLastCompile);
    }

    public void Dispose()
    {
        if (_pipeline.IsValueCreated) _pipeline.Value.Dispose();
    }
}
