// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A closure built without roots has its receiver flow analyzed from no roots of its own, and carries the report.
public sealed class ReceiverFlowReportingClosureBuilderTests
{
    [Fact]
    public void AClosureBuiltWithoutRootsIsAnalyzedFromNone()
    {
        var program = new ReachableProgram(null, ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(), [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
        var analyzer = new RecordingAnalyzer();
        var builder = new ReceiverFlowReportingClosureBuilder(new FixedClosure(program), analyzer, UnrecordedAnalysisStepRecorder.Instance);

        var built = builder.Build(null, []);

        Assert.Same(ReachabilityRoots.Empty, analyzer.Roots);
        Assert.Same(program, analyzer.Program);
        Assert.Null(built.ReceiverFlow);
    }

    private sealed class FixedClosure(ReachableProgram program) : IReachabilityClosureBuilder
    {
        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
            ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null) => program;
    }

    private sealed class RecordingAnalyzer : IReceiverFlowAnalyzer
    {
        public ReachableProgram? Program { get; private set; }

        public ReachabilityRoots? Roots { get; private set; }

        public ReceiverFlowResult Analyze(ReachableProgram program, ReachabilityRoots roots)
        {
            Program = program;
            Roots = roots;
            return new(null!, ImmutableDictionary<string, ImmutableArray<CliTypeIdentity>>.Empty);
        }
    }
}
