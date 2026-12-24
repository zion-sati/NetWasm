// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationFailureReporterTests
{
    private readonly List<CompilerProgressStage> _progress = [];
    private readonly List<object?[]> _written = [];
    private readonly List<object?[]> _completed = [];
    private readonly CompilerDiagnostic _diagnostic = new(DiagnosticCode.MissingApi, "missing");

    // The failure itself is thrown again where nothing adds to it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFailureNothingAddsToIsLeftAsItIs(bool compilerFailure)
    {
        Exception failure = compilerFailure ? new CompilerException(_diagnostic) : new InvalidOperationException("failed");

        Assert.Null(Report(failure, _diagnostic));

        Assert.Equal([CompilerProgressStage.Failed], _progress);
        Assert.Same(failure, Assert.Single(_written)[2]);
    }

    [Fact]
    public void AnEnrichedDiagnosticReplacesTheFailureItNames()
    {
        var failure = new CompilerException(_diagnostic);
        var bound = _diagnostic with { Method = "Run" };

        var reported = Assert.IsType<CompilerException>(Report(failure, bound));

        Assert.Same(bound, reported.Diagnostic);
        Assert.Same(failure, reported.InnerException);
        Assert.Same(reported, Assert.Single(_written)[2]);
    }

    [Theory]
    [InlineData(false, CompilerMetricsOutcome.Failed)]
    [InlineData(true, CompilerMetricsOutcome.Canceled)]
    public void TheMetricsObserverHearsTheOutcome(bool canceled, CompilerMetricsOutcome outcome)
    {
        Assert.Null(Report(canceled ? new OperationCanceledException() : new InvalidOperationException("failed"), _diagnostic, metrics: true));

        Assert.Equal([outcome, "layouts"], Assert.Single(_completed));
    }

    // An observer that fails does not replace the compilation's failure: both are reported.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnObserversOwnFailureGoesBesideTheCompilations(bool enriched)
    {
        var failure = new CompilerException(_diagnostic);
        var observerFailure = new InvalidOperationException("observer");

        var reported = Assert.IsType<AggregateException>(
            Report(failure, enriched ? _diagnostic with { Method = "Run" } : _diagnostic, metrics: true, observerFailure));

        Assert.Equal(2, reported.InnerExceptions.Count);
        Assert.Equal(!enriched, ReferenceEquals(failure, reported.InnerExceptions[0]));
        Assert.Same(observerFailure, reported.InnerExceptions[1]);
    }

    private Exception? Report(Exception failure, CompilerDiagnostic bound, bool metrics = false, Exception? observerFailure = null)
    {
        var request = metrics
            ? new CompilationMetricsRequest(StageFixtures.Silent<ICompilationMetricStageStarter>(),
                StageFixtures.Silent<ICompilationMetricCounterRecorder>(),
                EmissionFixtures.Fake<ICompilationMetricReportCompleter>((_, arguments) =>
                {
                    _completed.Add(arguments);
                    return observerFailure is null ? null : throw observerFailure;
                }))
            : null;
        return new CompilationFailureReporter(
            EmissionFixtures.Fake<ICompilerDiagnosticDependencyPathBinder>((_, _) => bound),
            EmissionFixtures.Fake<ICompilerDiagnosticOriginBinder>((_, arguments) => arguments[0]),
            StageFixtures.Recording<ICompilerFailureDiagnosticArtifactWriter>(_written),
            StageFixtures.Progress(_progress)).Report(new(EmissionFixtures.Options, request) { Stage = "layouts" }, failure);
    }
}
