// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A pipeline that ends with the services it is made of.
internal sealed class ComposedPipeline(ICompilationPipelineExecutor executor, IDisposable services) : ICompilationPipelineExecutor, IDisposable
{
    private readonly ICompilationPipelineExecutor _executor = executor ?? throw new ArgumentNullException(nameof(executor));
    private readonly IDisposable _services = services ?? throw new ArgumentNullException(nameof(services));

    public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false) =>
        _executor.Execute(options, serveFromLastCompile);

    public void Dispose() => _services.Dispose();
}
