// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Pipeline.Stages;

internal sealed class CompilationFailureReporter(
    ICompilerDiagnosticDependencyPathBinder dependencyPaths,
    ICompilerDiagnosticOriginBinder diagnosticOrigins,
    ICompilerFailureDiagnosticArtifactWriter artifacts,
    ICompilerProgressReporter progress) : ICompilationFailureReporter
{
    private readonly ICompilerDiagnosticDependencyPathBinder _dependencyPaths =
        dependencyPaths ?? throw new ArgumentNullException(nameof(dependencyPaths));
    private readonly ICompilerDiagnosticOriginBinder _diagnosticOrigins =
        diagnosticOrigins ?? throw new ArgumentNullException(nameof(diagnosticOrigins));
    private readonly ICompilerFailureDiagnosticArtifactWriter _artifacts =
        artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerProgressReporter _progress = progress ?? throw new ArgumentNullException(nameof(progress));

    public Exception? Report(CompilationRun run, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(exception);
        _progress.Report(CompilerProgressStage.Failed);
        CompilerException? enrichedFailure = null;
        if (exception is CompilerException failure)
        {
            var diagnostic = _dependencyPaths.Bind(failure.Diagnostic, run.TypeDependencyPaths);
            diagnostic = _diagnosticOrigins.Bind(diagnostic, run.AssemblySources, run.Options.ReferenceOrigins);
            if (!ReferenceEquals(diagnostic, failure.Diagnostic))
                enrichedFailure = new CompilerException(diagnostic, failure);
        }
        run.Metrics?.Stages.Start(CompilerMetricStage.FailureReporting);
        Exception? observerFailure = null;
        try
        {
            _artifacts.WriteFailure(run.Options, run.Stage, enrichedFailure ?? exception);
        }
        finally
        {
            observerFailure = CompleteFailure(run.Metrics, exception, run.Stage);
        }
        // The compilation's failure stays first; a metrics observer that failed reporting it goes beside it.
        return observerFailure is null ? enrichedFailure : new AggregateException(enrichedFailure ?? exception, observerFailure);
    }

    // Reports the failed compilation to the metrics observer, and returns the observer's exception rather than let it
    // replace the compilation's.
    private static Exception? CompleteFailure(CompilationMetricsRequest? metrics, Exception exception, string stage)
    {
        try
        {
            metrics?.Reports.Complete(
                exception is OperationCanceledException
                    ? CompilerMetricsOutcome.Canceled
                    : CompilerMetricsOutcome.Failed,
                stage);
            return null;
        }
        catch (Exception observerFailure)
        {
            return observerFailure;
        }
    }
}
