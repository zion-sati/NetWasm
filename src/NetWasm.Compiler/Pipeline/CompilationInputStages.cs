// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

/// <summary>Where a compile keeps its compiled units and inputs, when it keeps them.</summary>
internal static class CompiledUnitPolicy
{
    // Units serve every level; the hosts turn them on by default at O0 only. A barebones program keeps none: an edit
    // that adds a construct it may not use must reach the check of the whole program, which the early cutoff skips.
    public static string? DirectoryFor(CompilerOptions options) =>
        options.CompiledUnits && options.DiagnosticTracePath is null && !options.Barebones
            ? options.IntermediateOutputPath
            : null;

}

/// <summary>This compile's inputs and how they differ from the last compile's.</summary>
internal sealed record CompilationInputObservation(
    string Directory,
    CompilationInputs Previous,
    CompilationInputs Current,
    CompilationInputChanges Changes)
{
    // A plain account of the changes, kept with the inputs.
    public string Report { get; init; } = "";
    // Whether managed optimizations analyze each method alone: O0's (or no optimization's)
    // defaults run no analysis across methods (inlining, constant arguments, call folding),
    // so a method's code depends on its own body alone.
    public bool MethodLocalAnalysis { get; init; } = true;
}

internal interface ICompilationInputDetector
{
    // Fingerprints the inputs and compares them with the last compile's; null when the
    // compile keeps no units.
    CompilationInputObservation? Detect(CompilerOptions options, MetadataCompilationSnapshot metadata);
}

internal interface ICompilationInputRecorder
{
    // Keeps a successful compile's inputs and its methods' contributions for the next
    // compile to compare with, and reports whether the edited methods kept theirs.
    void Record(CompilationInputObservation? observation, ReachableProgram program);

    // Keeps the inputs of a compile the early cutoff served from the last one, whose
    // methods each contributed what they did then.
    void Record(CompilationInputObservation observation);
}

internal sealed class CompilationInputDetector(
    ICompilationInputReader inputs,
    NetWasm.Compiler.Wasm.Units.IUnitInputsLoader loader,
    ICompilationInputComparer comparer,
    IInputChangeReportWriter reports,
    IManagedOptimizationModeResolver optimizationModes) : ICompilationInputDetector
{
    private readonly ICompilationInputReader _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly NetWasm.Compiler.Wasm.Units.IUnitInputsLoader _loader = loader ?? throw new ArgumentNullException(nameof(loader));
    private readonly ICompilationInputComparer _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
    private readonly IInputChangeReportWriter _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    private readonly IManagedOptimizationModeResolver _optimizationModes =
        optimizationModes ?? throw new ArgumentNullException(nameof(optimizationModes));

    // Whether managed optimizations analyze each method alone: in the development mode, without overrides
    // (overrides naming the defaults are none).
    private bool AnalysesMethodsLocally(CompilerOptions options) =>
        _optimizationModes.Resolve(options.Optimization) == ManagedOptimizationMode.Development &&
        (options.OptimizationOverrides is null ||
         options.OptimizationOverrides == new WasmOptimizationOverrides());

    public CompilationInputObservation? Detect(CompilerOptions options, MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(metadata);
        if (CompiledUnitPolicy.DirectoryFor(options) is not { } directory)
            return null;
        var started = Stopwatch.GetTimestamp();
        var previous = _loader.Load(directory) is { } kept
            ? CompilationInputsFormat.Read(kept)
            : CompilationInputs.Empty;
        var current = _inputs.Read(metadata, previous);
        var changes = _comparer.Compare(previous, current);
        var elapsed = Stopwatch.GetElapsedTime(started);
        return new(directory, previous, current, changes)
        {
            MethodLocalAnalysis = AnalysesMethodsLocally(options),
            Report = _reports.Write(changes) + "read in " +
                elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms\n",
        };
    }
}

internal sealed class CompilationInputRecorder(
    NetWasm.Compiler.Wasm.Units.IUnitInputsCommitter committer,
    IMethodContributionAttacher contributions,
    IContributionReportWriter contributionReports,
    IEarlyCutoffJudge cutoffs) : ICompilationInputRecorder
{
    private readonly NetWasm.Compiler.Wasm.Units.IUnitInputsCommitter _committer =
        committer ?? throw new ArgumentNullException(nameof(committer));
    private readonly IMethodContributionAttacher _contributions =
        contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IContributionReportWriter _contributionReports =
        contributionReports ?? throw new ArgumentNullException(nameof(contributionReports));
    private readonly IEarlyCutoffJudge _cutoffs = cutoffs ?? throw new ArgumentNullException(nameof(cutoffs));

    public void Record(CompilationInputObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var current = observation.Current with
        {
            Contributions = observation.Previous.Contributions,
            Items = observation.Previous.Items,
        };
        _committer.Commit(observation.Directory, CompilationInputsFormat.Write(current), observation.Report);
    }

    public void Record(CompilationInputObservation? observation, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (observation is null)
            return;
        var current = _contributions.Attach(observation.Current, program);
        _committer.Commit(observation.Directory, CompilationInputsFormat.Write(current),
            observation.Report +
            _contributionReports.Describe(observation.Previous, current, observation.Changes) +
            _cutoffs.Judge(observation, current).Report);
    }
}
