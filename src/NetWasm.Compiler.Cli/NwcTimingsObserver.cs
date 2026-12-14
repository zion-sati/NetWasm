// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Cli;

// -timings+: one line after the compile with each stage's time, in the order the stages ran, and the total, so a
// build (MSBuild shows nwc's output) says where an edit's compile went:
//   nwc timings: metadata 95 ms, preparation 12 ms, early cutoff 40 ms, analysis 610 ms, ... total 1,020 ms
internal sealed class NwcTimingsObserver(IConsole console) : ICompilerMetricsObserver
{
    private readonly IConsole _console = console ?? throw new ArgumentNullException(nameof(console));

    public void Report(CompilerMetricsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _console.WriteLine(Format(report));
    }

    internal static string Format(CompilerMetricsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var stages = report.Stages
            .GroupBy(static stage => stage.Stage)
            .Select(static group => $"{Name(group.Key)} {Milliseconds(group.Aggregate(TimeSpan.Zero, static (sum, stage) => sum + stage.Duration))}");
        var outcome = report.Outcome == CompilerMetricsOutcome.Succeeded ? "" : $" ({report.Outcome.ToString().ToLowerInvariant()})";
        return $"nwc timings: {string.Join(", ", stages)}; total {Milliseconds(report.TotalDuration)}{outcome}";
    }

    private static string Milliseconds(TimeSpan duration) =>
        string.Create(CultureInfo.InvariantCulture, $"{duration.TotalMilliseconds:N0} ms");

    private static string Name(CompilerMetricStage stage) => stage switch
    {
        CompilerMetricStage.Initialization => "initialization",
        CompilerMetricStage.Metadata => "metadata",
        CompilerMetricStage.Preparation => "preparation",
        CompilerMetricStage.EarlyCutoff => "early cutoff",
        CompilerMetricStage.Analysis => "analysis",
        CompilerMetricStage.Layouts => "layouts",
        CompilerMetricStage.RootMaps => "root maps",
        CompilerMetricStage.LoweringAndEmission => "emission",
        CompilerMetricStage.Complexity => "complexity",
        CompilerMetricStage.ValidationAndDiagnostics => "validation",
        CompilerMetricStage.InteropManifest => "interop manifest",
        CompilerMetricStage.ResultProjectionAndBinding => "results",
        CompilerMetricStage.FailureReporting => "failure report",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "The compile reported a stage nwc has no name for."),
    };
}
