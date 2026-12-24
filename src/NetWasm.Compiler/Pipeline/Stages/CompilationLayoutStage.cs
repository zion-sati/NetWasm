// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationLayoutStage(
    ICompilationLayoutBuilder layouts,
    ICompilerLayoutDiagnosticArtifactWriter artifacts,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationLayoutStage
{
    private readonly ICompilationLayoutBuilder _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly ICompilerLayoutDiagnosticArtifactWriter _artifacts =
        artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public CompilationLayouts Compile(CompilationRun run, MetadataCompilationSnapshot metadata, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(run);
        _stages.Start(run, "layouts", CompilerMetricStage.Layouts);
        var compiled = _layouts.Compile(metadata, program, run.Options.Target);
        _artifacts.WriteLayouts(run.Options, compiled.Snapshot);
        _counter.Count(run, "objectLayouts", compiled.Snapshot.ObjectLayouts.Count);
        _counter.Count(run, "valueLayouts", compiled.Snapshot.ValueLayouts.Count);
        _counter.Count(run, "dataSegments", compiled.Snapshot.DataSegments.Length);
        _progress.Report(CompilerProgressStage.Layouts);
        return compiled;
    }
}
