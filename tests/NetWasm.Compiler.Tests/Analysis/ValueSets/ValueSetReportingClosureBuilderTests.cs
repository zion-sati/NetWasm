// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueSetReportingClosureBuilderTests
{
    // The first program is analyzed, with the roots it was built from, and its report goes on every later one.
    [Fact]
    public void TheFirstProgramsReportGoesOnEveryProgram()
    {
        var (inner, analyzer, steps) = (new Inner(), new Analyzer(), new RecordingAnalysisSteps());
        var builder = new ValueSetReportingClosureBuilder(inner, analyzer, steps);
        var roots = ReachabilityRoots.Empty with { Methods = [new(new("Values"), 1)] };

        var first = builder.Build(null, [], roots);
        var second = builder.Build(null, []);

        Assert.Same(analyzer.Report, first.ValueSets);
        Assert.Same(analyzer.Report, second.ValueSets);
        Assert.Equal([roots], analyzer.Roots);
        Assert.Equal([roots, null], inner.Roots);
        Assert.Equal(["value sets"], steps.Steps);
    }

    [Fact]
    public void AProgramBuiltWithoutRootsIsAnalyzedWithNone()
    {
        var analyzer = new Analyzer();
        new ValueSetReportingClosureBuilder(new Inner(), analyzer, new RecordingAnalysisSteps()).Build(null, []);
        Assert.Same(ReachabilityRoots.Empty, Assert.Single(analyzer.Roots));
    }

    private sealed class Inner : IReachabilityClosureBuilder
    {
        public List<ReachabilityRoots?> Roots { get; } = [];

        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports, ReachabilityRoots? roots = null,
            ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
        {
            Roots.Add(roots);
            return ValidationTestData.Program();
        }
    }

    private sealed class Analyzer : IValueSetAnalyzer
    {
        public ValueSetReport Report { get; } = new(0, 0, []);

        public List<ReachabilityRoots> Roots { get; } = [];

        public ValueSetReport Analyze(ReachableProgram program, ReachabilityRoots roots)
        {
            Roots.Add(roots);
            return Report;
        }
    }
}
