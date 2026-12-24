// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class InteropManifestStage(
    IHostInteropManifestBuilder manifests,
    ICompilerProgressReporter progress,
    ICompilationStageStarter stages) : IInteropManifestStage
{
    private readonly IHostInteropManifestBuilder _manifests =
        manifests ?? throw new ArgumentNullException(nameof(manifests));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));

    public HostInteropManifest Build(CompilationRun run, ReachableProgram program, CompilationPreparation prepared, CompilationLayouts layouts,
        CompilationEmission emitted)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(emitted);
        _stages.Start(run, "interop manifest", CompilerMetricStage.InteropManifest);
        var manifest = _manifests.Build(program, prepared.Exports, layouts.Snapshot,
            [.. emitted.Result.UnchangedImports.Select(import => import.Module), .. run.Options.ImportModules],
            emitted.Result.UnchangedImports);
        _progress.Report(CompilerProgressStage.InteropManifest);
        return manifest;
    }
}
