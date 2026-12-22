// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline.Stages;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationPipelineExecutor(
    ICompilationMetricsRequestFactory metricsRequests,
    ICompilerProgressReporter progress,
    ICompilerInitialDiagnosticArtifactWriter initialArtifacts,
    IProgramMetadataOpener metadataOpener,
    IProgramMetadataStage metadataStage,
    ICompilationEntryStage entry,
    IEarlyCutoffEmitter earlyCutoff,
    IPatchedCompilationKeeper patched,
    ICompilationAnalysisStage analysis,
    ICompilationLayoutStage layouts,
    ICompiledUnitStateFactory unitStates,
    ICompilationRootMapStage rootMaps,
    ICompilationEmissionStage emission,
    IEmittedProgramReportStage reports,
    IInteropManifestStage interopManifests,
    ICompilerSuccessDiagnosticArtifactWriter successArtifacts,
    ICompilationResultStage results,
    ICompilationKeeper keeper,
    ICompilationFailureReporter failures,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter) : ICompilationPipelineExecutor
{
    private readonly ICompilationMetricsRequestFactory _metricsRequests =
        metricsRequests ?? throw new ArgumentNullException(nameof(metricsRequests));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilerInitialDiagnosticArtifactWriter _initialArtifacts =
        initialArtifacts ?? throw new ArgumentNullException(nameof(initialArtifacts));
    private readonly IProgramMetadataOpener _metadataOpener =
        metadataOpener ?? throw new ArgumentNullException(nameof(metadataOpener));
    private readonly IProgramMetadataStage _metadataStage =
        metadataStage ?? throw new ArgumentNullException(nameof(metadataStage));
    private readonly ICompilationEntryStage _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    private readonly IEarlyCutoffEmitter _earlyCutoff = earlyCutoff ?? throw new ArgumentNullException(nameof(earlyCutoff));
    private readonly IPatchedCompilationKeeper _patched = patched ?? throw new ArgumentNullException(nameof(patched));
    private readonly ICompilationAnalysisStage _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private readonly ICompilationLayoutStage _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly ICompiledUnitStateFactory _unitStates =
        unitStates ?? throw new ArgumentNullException(nameof(unitStates));
    private readonly ICompilationRootMapStage _rootMaps = rootMaps ?? throw new ArgumentNullException(nameof(rootMaps));
    private readonly ICompilationEmissionStage _emission = emission ?? throw new ArgumentNullException(nameof(emission));
    private readonly IEmittedProgramReportStage _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    private readonly IInteropManifestStage _interopManifests =
        interopManifests ?? throw new ArgumentNullException(nameof(interopManifests));
    private readonly ICompilerSuccessDiagnosticArtifactWriter _successArtifacts =
        successArtifacts ?? throw new ArgumentNullException(nameof(successArtifacts));
    private readonly ICompilationResultStage _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly ICompilationKeeper _keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
    private readonly ICompilationFailureReporter _failures = failures ?? throw new ArgumentNullException(nameof(failures));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));

    public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        var run = new CompilationRun(options, options.MetricsObserver is null
            ? null
            : _metricsRequests.Create(options.MetricsObserver));
        // Set as the success report goes to the metrics observer, whose exception is then the caller's own, not the
        // compilation's.
        var succeeded = false;
        run.Metrics?.Stages.Start(CompilerMetricStage.Initialization);
        try
        {
            _progress.Report(CompilerProgressStage.Start);
            _initialArtifacts.WriteInitialArtifacts(options);
            _stages.Start(run, "metadata", CompilerMetricStage.Metadata);
            CompilationOutcome outcome;
            using (var lease = _metadataOpener.Open(options))
            {
                var metadata = _metadataStage.Read(run, lease.Snapshot);
                var prepared = _entry.Prepare(run, metadata);

                // When only bodies changed and the edited methods add what they did, the last
                // compile's module is patched with them instead (not under verification, which
                // proves the cutoff against a full compile below).
                EarlyCutoffEmission? declined = null;
                if (serveFromLastCompile && metadata.Inputs is { } changed && !options.VerifyCompiledUnits)
                {
                    _stages.Start(run, "early cutoff", CompilerMetricStage.EarlyCutoff);
                    var served = _earlyCutoff.Emit(new(options, metadata.Snapshot, prepared, changed));
                    if (_patched.Keep(options, changed, served) is { } module)
                    {
                        _counter.Count(run, "moduleBytes", module.ApplicationModule.Length);
                        _successArtifacts.WriteSuccess(options);
                        _progress.Report(CompilerProgressStage.Complete);
                        succeeded = true;
                        run.Metrics?.Reports.Complete(CompilerMetricsOutcome.Succeeded, null);
                        return new CompilationOutcome(null, module);
                    }
                    declined = served;
                }
                outcome = Compile(run, metadata, prepared, declined);
            }
            succeeded = true;
            run.Metrics?.Reports.Complete(CompilerMetricsOutcome.Succeeded, null);
            return outcome;
        }
        catch (Exception exception) when (!succeeded)
        {
            if (_failures.Report(run, exception) is { } reported)
                throw reported;
            throw;
        }
    }

    private CompilationOutcome Compile(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared,
        EarlyCutoffEmission? declined)
    {
        var options = run.Options;
        var analyzed = _analysis.Analyze(run, metadata, prepared);
        var layouts = _layouts.Compile(run, metadata.Snapshot, analyzed.Program);
        _stages.Start(run, "root maps", CompilerMetricStage.RootMaps);
        // Verification proves the early cutoff too: where it applies, it patches the
        // last compile's module, which this compile's must equal. It reads the last
        // compile, so it runs before emission keeps this one.
        var cutoff = options.VerifyCompiledUnits && metadata.Inputs is { } inputs
            ? _earlyCutoff.Emit(new(options, metadata.Snapshot, prepared, inputs))
            : declined;
        // The last compile's units serve root maps and emission.
        using var units = _unitStates.Create(options, metadata.Snapshot, metadata.Inputs, analyzed.Program,
            prepared.OptimizationSettings.BranchPrefixDuplication,
            prepared.OptimizationSettings.DispatcherElimination,
            servedFrom: cutoff?.Module is not null ? cutoff.Kept : null);
        var program = _rootMaps.Map(run, metadata.Snapshot, layouts, analyzed.Program, units);
        var emitted = _emission.Emit(run, metadata, prepared, analyzed with { Program = program }, layouts, units, cutoff);
        _reports.Write(run, metadata.Snapshot, program, emitted.Emission, layouts, prepared.Entry.EntryPoint);
        var manifest = _interopManifests.Build(run, program, prepared, layouts, emitted.Emission);
        _successArtifacts.WriteSuccess(options);
        _progress.Report(CompilerProgressStage.Complete);
        var result = _results.Project(run, program, layouts, emitted, manifest);
        var module = ModuleCompilationResult.Of(result);
        _keeper.Keep(options, metadata.Inputs, cutoff, units, program, module, emitted.Emission.TypeSymbols);
        return new CompilationOutcome(result, module);
    }
}
