// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Pipeline.Warnings;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationPipelineExecutor(
    ICompilationMetricsRequestFactory metricsRequests,
    ICompilerProgressReporter progress,
    ICompilerInitialDiagnosticArtifactWriter initialArtifacts,
    ILastCompilationInputReader lastInputs,
    IKeptDefinitionSelector definitions,
    IProgramMetadataOpener metadataOpener,
    IProgramMetadataStage metadataStage,
    ICompilationEntryStage entry,
    IEarlyCutoffEmitter earlyCutoff,
    IRunningProgramPreparer running,
    IPatchedCompilationKeeper patched,
    ICompilationAnalysisStage analysis,
    IUnusedEventLoopRemover eventLoops,
    ICompilationLayoutStage layouts,
    ICompiledUnitStateFactory unitStates,
    ICompilationRootMapStage rootMaps,
    ICompilationEmissionStage emission,
    IEmittedProgramReportStage reports,
    IInteropManifestStage interopManifests,
    ICompilerSuccessDiagnosticArtifactWriter successArtifacts,
    ICompilationResultStage results,
    ICompilationKeeper keeper,
    IProgramWarningCollector warnings,
    IProgramWarningReporter warningReports,
    ICompilationFailureReporter failures,
    ICompilationStageStarter stages,
    ICompilationRunCounter counter,
    IFullCompileAdmitter fullCompiles,
    IWholeCompileReporter wholeCompiles) : ICompilationPipelineExecutor
{
    private readonly ICompilationMetricsRequestFactory _metricsRequests =
        metricsRequests ?? throw new ArgumentNullException(nameof(metricsRequests));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));
    private readonly ICompilerInitialDiagnosticArtifactWriter _initialArtifacts =
        initialArtifacts ?? throw new ArgumentNullException(nameof(initialArtifacts));
    private readonly ILastCompilationInputReader _lastInputs = lastInputs ?? throw new ArgumentNullException(nameof(lastInputs));
    private readonly IKeptDefinitionSelector _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IProgramMetadataOpener _metadataOpener =
        metadataOpener ?? throw new ArgumentNullException(nameof(metadataOpener));
    private readonly IProgramMetadataStage _metadataStage =
        metadataStage ?? throw new ArgumentNullException(nameof(metadataStage));
    private readonly ICompilationEntryStage _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    private readonly IEarlyCutoffEmitter _earlyCutoff = earlyCutoff ?? throw new ArgumentNullException(nameof(earlyCutoff));
    private readonly IRunningProgramPreparer _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IPatchedCompilationKeeper _patched = patched ?? throw new ArgumentNullException(nameof(patched));
    private readonly ICompilationAnalysisStage _analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    private readonly IUnusedEventLoopRemover _eventLoops = eventLoops ?? throw new ArgumentNullException(nameof(eventLoops));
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
    private readonly IProgramWarningCollector _warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
    private readonly IProgramWarningReporter _warningReports = warningReports ?? throw new ArgumentNullException(nameof(warningReports));
    private readonly ICompilationFailureReporter _failures = failures ?? throw new ArgumentNullException(nameof(failures));
    private readonly ICompilationStageStarter _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    private readonly ICompilationRunCounter _counter = counter ?? throw new ArgumentNullException(nameof(counter));
    private readonly IFullCompileAdmitter _fullCompiles = fullCompiles ?? throw new ArgumentNullException(nameof(fullCompiles));
    private readonly IWholeCompileReporter _wholeCompiles = wholeCompiles ?? throw new ArgumentNullException(nameof(wholeCompiles));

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
            var last = _lastInputs.Read(options);
            var assigned = serveFromLastCompile ? _definitions.Select(options, last) : null;
            CompilationOutcome? outcome = null;
            EarlyCutoffEmission? declined = null;
            while (outcome is null)
            {
                using var lease = _metadataOpener.Open(options, assigned);
                var metadata = _metadataStage.Read(run, lease.Snapshot, last);
                var prepared = _entry.Prepare(run, metadata);

                // When only bodies changed and the edited methods add what they did, the last
                // compile's module is patched with them instead (not under verification, which
                // proves the cutoff against a full compile below).
                if (serveFromLastCompile && declined is null && metadata.Inputs is { } changed && !options.VerifyCompiledUnits)
                {
                    _stages.Start(run, "early cutoff", CompilerMetricStage.EarlyCutoff);
                    var served = _earlyCutoff.Emit(new(options, metadata.Snapshot, prepared, changed));
                    if (_patched.Keep(options, metadata.Snapshot, changed, served) is { } module)
                    {
                        _warningReports.Report(module.Warnings);
                        _counter.Count(run, "moduleBytes", module.ApplicationModule.Length);
                        _successArtifacts.WriteSuccess(options);
                        _progress.Report(CompilerProgressStage.Complete);
                        succeeded = true;
                        run.Metrics?.Reports.Complete(CompilerMetricsOutcome.Succeeded, null);
                        return new CompilationOutcome(null, module);
                    }
                    declined = served;
                    // A loaded compiler ends here, and the nwc that asked it tells why.
                    _fullCompiles.Admit();
                    _wholeCompiles.Report(options, changed.Previous, served);
                    // Then an ordinary compile whose program takes the running one's place.
                    if (assigned is not null) (outcome, declined) = CompileInPlace(run, metadata, new(options, metadata.Snapshot, prepared, changed), served);
                }
                // A full compile writes what a clean build does, so it knows definitions by their images alone: where the last
                // compile assigned others, they are read again.
                if (outcome is null && (assigned is null || metadata.Snapshot.HasImageDefinitions))
                {
                    _fullCompiles.Admit();
                    outcome = Compile(run, metadata, prepared, declined);
                }
                assigned = null;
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

    private (CompilationOutcome? Outcome, EarlyCutoffEmission Declined) CompileInPlace(CompilationRun run, ProgramMetadata metadata,
        EarlyCutoffRequest request, EarlyCutoffEmission declined)
    {
        // Nothing runs before the first compile, so nothing starts again.
        if (request.Inputs.Previous.Assemblies.IsEmpty) return (null, declined);
        if (!_running.Prepare(request).Holds(out var prepared, out var unread)) return (null, StartsAgain(unread));
        try
        {
            return (Compile(run, metadata, prepared, declined), declined);
        }
        catch (RunningProgramObstacleException obstacle)
        {
            return (null, StartsAgain(obstacle.Message));
        }

        EarlyCutoffEmission StartsAgain(string reason) =>
            declined with { RestartReason = reason, Account = $"{declined.Account}running program: starts again ({reason})\n" };
    }

    private CompilationOutcome Compile(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared,
        EarlyCutoffEmission? declined)
    {
        try
        {
            return CompileProgram(run, metadata, prepared, declined);
        }
        // An error is reported as a whole analysis finds it.
        catch (CompilerException error) when (run.StartsFromKeptProgram)
        {
            run.StartsFromKeptProgram = false;
            run.AnalyzesEveryMethod = true;
            run.AnalysisAccount = $"analysis: every method ({error.Message})\n";
            return CompileProgram(run, metadata, prepared, declined);
        }
    }

    private CompilationOutcome CompileProgram(CompilationRun run, ProgramMetadata metadata, CompilationPreparation prepared,
        EarlyCutoffEmission? declined)
    {
        var options = run.Options;
        var analyzed = _analysis.Analyze(run, metadata, prepared);
        prepared = _eventLoops.Remove(prepared, metadata.Snapshot, analyzed.Program);
        var warnings = _warnings.Collect(analyzed.Program, metadata.Symbols, prepared);
        // A compile that starts from the kept program may start over, so it tells of them once nothing more can fail.
        if (!run.StartsFromKeptProgram) _warningReports.Report(warnings);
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
        var program = _rootMaps.Map(run, metadata.Snapshot, layouts, analyzed.Program, prepared.OptimizationSettings.IdleTargets, units);
        var emitted = _emission.Emit(run, metadata, prepared, analyzed with { Program = program }, layouts, units, cutoff);
        _reports.Write(run, metadata.Snapshot, program, emitted.Emission, layouts, prepared.Entry.EntryPoint);
        var manifest = _interopManifests.Build(run, program, prepared, layouts, emitted.Emission);
        if (run.StartsFromKeptProgram) _warningReports.Report(warnings);
        _successArtifacts.WriteSuccess(options);
        _progress.Report(CompilerProgressStage.Complete);
        var result = _results.Project(run, program, layouts, emitted, manifest);
        var module = ModuleCompilationResult.Of(result) with
        {
            RestartReason = cutoff?.RestartReason ?? emitted.Emission.Placement.RestartReason,
            Warnings = warnings,
        };
        _keeper.Keep(options, metadata.Inputs is { } observed ? observed with { Report = observed.Report + run.AnalysisAccount } : null, cutoff is null ? null : cutoff with { Account = cutoff.Account + emitted.Emission.Placement.Account },
            units, program, module, emitted.Emission);
        // The entry point's row in the image the build has now, which the kept compile knows by the running program's token.
        return new CompilationOutcome(result, module.EntryPointToken is { } token
            ? module with { EntryPointToken = metadata.Snapshot.EntryAssemblyTokens.InImage(token) }
            : module);
    }
}
