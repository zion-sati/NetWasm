// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class ProgramMetadataStage(
    ICompilationMetadataStage metadataStage,
    ICompilationInputDetector inputs,
    ISymbolFormatterFactory symbols,
    ICompilerProgressReporter progress,
    ICompilationRunCounter counter) : IProgramMetadataStage
{
    private readonly ICompilationMetadataStage _metadataStage =
        metadataStage ?? throw new ArgumentNullException(nameof(metadataStage));
    private readonly ICompilationInputDetector _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly ISymbolFormatterFactory _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public ProgramMetadata Read(CompilationRun run, MetadataCompilationSnapshot metadata, LastCompilationInputs? last)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(metadata);
        var options = run.Options;
        if (!options.ReferenceOrigins.IsDefaultOrEmpty)
            run.AssemblySources = metadata.Assemblies.Select(assembly =>
                new CompilationAssemblySource(assembly.Identity, assembly.Path)).ToImmutableArray();
        _metadataStage.ValidateAndWrite(options, metadata);
        var inputs = last is null ? null : _inputs.Detect(options, metadata, last);
        var symbols = _symbols.Create(metadata);
        _counter.Count(run, "referenceAssemblies", options.ReferencePaths.Length);
        _progress.Report(CompilerProgressStage.Metadata);
        return new(metadata, symbols, inputs);
    }
}
