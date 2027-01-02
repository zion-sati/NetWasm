// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationRootMapStage(
    ICompilationRootMapBuilder rootMaps,
    ICompilerRootMapDiagnosticArtifactWriter artifacts,
    ICompilerProgressReporter progress,
    ICompilationRunCounter counter) : ICompilationRootMapStage
{
    private readonly ICompilationRootMapBuilder _rootMaps = rootMaps ?? throw new ArgumentNullException(nameof(rootMaps));
    private readonly ICompilerRootMapDiagnosticArtifactWriter _artifacts =
        artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public ReachableProgram Map(CompilationRun run, MetadataCompilationSnapshot metadata, CompilationLayouts layouts, ReachableProgram program,
        IdleTargetPolicy idleTargets, CompiledUnitState? units)
    {
        ArgumentNullException.ThrowIfNull(run);
        var mapped = _rootMaps.Analyze(metadata, layouts, program, idleTargets, units);
        _artifacts.WriteRootMaps(run.Options, mapped);
        _counter.Count(run, "methodRootMaps", mapped.RootMaps.Count);
        _counter.Count(run, "constructedRootMaps", mapped.ConstructedRootMaps.Count);
        _progress.Report(CompilerProgressStage.RootMaps);
        return mapped;
    }
}
