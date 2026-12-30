// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.HotReload;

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
    // This compile, on every file it keeps, and the last one, on those it kept.
    public Guid Compile { get; init; }
    public Guid LastCompile { get; init; }
    // A plain account of the changes, kept with the inputs.
    public string Report { get; init; } = "";
    // Whether managed optimizations analyze each method alone: O0's (or no optimization's)
    // defaults run no analysis across methods (inlining, constant arguments, call folding),
    // so a method's code depends on its own body alone.
    public bool MethodLocalAnalysis { get; init; } = true;
    // Whether the program starts again with this compile's code, so that no call of the last one's still waits.
    public bool StartsAgain { get; init; }
    // Whether the last compile was asked to serve this one and could not, which the report says.
    public bool IsDeclined { get; init; }
}

internal interface ICompilationInputDetector
{
    // Fingerprints the inputs and compares them with the last compile's.
    CompilationInputObservation Detect(CompilerOptions options, MetadataCompilationSnapshot metadata, LastCompilationInputs last);
}

internal interface ICompilationInputRecorder
{
    // Keeps a successful compile's inputs and its methods' contributions for the next
    // compile to compare with, and reports whether the edited methods kept theirs.
    void Record(CompilationInputObservation? observation, ReachableProgram program);

    // Keeps the inputs of a compile the early cutoff served from the last one, whose
    // methods each contributed what they did then. Calls of those it wrote can wait at the given places.
    void Record(CompilationInputObservation observation, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> suspensions);
}

internal sealed class CompilationInputDetector(
    ICompilationInputReader inputs,
    ICompilationInputComparer comparer,
    IOlderImageKeeper olderImages,
    IInputChangeReportWriter reports,
    IManagedOptimizationModeResolver optimizationModes,
    ICompileIdSource ids) : ICompilationInputDetector
{
    private readonly ICompilationInputReader _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly ICompilationInputComparer _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
    private readonly IOlderImageKeeper _olderImages = olderImages ?? throw new ArgumentNullException(nameof(olderImages));
    private readonly IInputChangeReportWriter _reports = reports ?? throw new ArgumentNullException(nameof(reports));
    private readonly IManagedOptimizationModeResolver _optimizationModes =
        optimizationModes ?? throw new ArgumentNullException(nameof(optimizationModes));
    private readonly ICompileIdSource _ids = ids ?? throw new ArgumentNullException(nameof(ids));

    // Whether managed optimizations analyze each method alone: in the development mode, without overrides
    // (overrides naming the defaults are none).
    private bool AnalysesMethodsLocally(CompilerOptions options) =>
        _optimizationModes.Resolve(options.Optimization) == ManagedOptimizationMode.Development &&
        (options.OptimizationOverrides is null ||
         options.OptimizationOverrides == new WasmOptimizationOverrides());

    public CompilationInputObservation Detect(CompilerOptions options, MetadataCompilationSnapshot metadata, LastCompilationInputs last)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(last);
        var started = Stopwatch.GetTimestamp();
        var current = _inputs.Read(metadata, last.Inputs, options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal));
        var changes = _comparer.Compare(last.Inputs, current);
        var elapsed = Stopwatch.GetElapsedTime(started);
        return new(last.Directory, last.Inputs, current with { OlderImages = _olderImages.Keep(last.Inputs, current) }, changes)
        {
            Compile = _ids.Next(),
            LastCompile = last.Compile,
            MethodLocalAnalysis = AnalysesMethodsLocally(options),
            Report = _reports.Write(changes) + "read in " +
                elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + " ms\n",
        };
    }
}

internal sealed class CompilationInputRecorder(
    NetWasm.Compiler.Wasm.Units.IUnitKeptCompileInvalidator keptCompiles,
    ICompilationInputCommitter committer,
    IMethodContributionAttacher contributions,
    IContributionReportWriter contributionReports,
    IEarlyCutoffJudge cutoffs,
    IKeptSuspensionReader suspensions) : ICompilationInputRecorder
{
    private readonly NetWasm.Compiler.Wasm.Units.IUnitKeptCompileInvalidator _keptCompiles =
        keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly ICompilationInputCommitter _committer =
        committer ?? throw new ArgumentNullException(nameof(committer));
    private readonly IMethodContributionAttacher _contributions =
        contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IContributionReportWriter _contributionReports =
        contributionReports ?? throw new ArgumentNullException(nameof(contributionReports));
    private readonly IEarlyCutoffJudge _cutoffs = cutoffs ?? throw new ArgumentNullException(nameof(cutoffs));
    private readonly IKeptSuspensionReader _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));

    public void Record(CompilationInputObservation observation, FrozenDictionary<string, ImmutableArray<SuspensionPoint>> suspensions)
    {
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(suspensions);
        var current = observation.Current with
        {
            Contributions = observation.Previous.Contributions,
            Items = observation.Previous.Items,
            // Those of the methods it left alone stay, also where the program starts again.
            Suspensions = _suspensions.Read(observation with { StartsAgain = false }, suspensions),
        };
        Commit(observation, current, observation.Report);
    }

    public void Record(CompilationInputObservation? observation, ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (observation is null)
            return;
        var current = _contributions.Attach(observation.Current, program) with
        {
            Suspensions = _suspensions.Read(observation, program.Suspensions),
        };
        Commit(observation, current, observation.Report +
            _contributionReports.Describe(observation.Previous, current, observation.Changes) +
            // Judged by the inputs alone, it might apply to an edit that the last compile did not serve.
            (observation.IsDeclined ? "" : _cutoffs.Judge(observation, current).Report));
    }

    // The compile kept is of the inputs before these, so it is not read with them.
    private void Commit(CompilationInputObservation observation, CompilationInputs inputs, string report)
    {
        _keptCompiles.Invalidate(observation.Directory);
        // A program that starts again has no objects of the types that are gone.
        _committer.Commit(new(observation.Directory, observation.StartsAgain ? inputs with { OlderImages = [] } : inputs) { Compile = observation.Compile }, report);
    }
}
