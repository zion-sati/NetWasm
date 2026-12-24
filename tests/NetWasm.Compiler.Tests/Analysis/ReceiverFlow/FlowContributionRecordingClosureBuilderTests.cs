// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// The flow contributions are recorded once, on the program the inner closure builder finally gives (a reducing builder
// builds one each round), and that recorded program is the build's.
public sealed class FlowContributionRecordingClosureBuilderTests
{
    [Fact]
    public void ItRecordsTheProgramTheInnerBuilderGivesOnce()
    {
        var built = Program();
        var recorded = Program();
        var inner = new FixedClosureBuilder(built);
        var recorder = new CountingRecorder(recorded);
        var roots = ReachabilityRoots.Empty;

        var program = new FlowContributionRecordingClosureBuilder(inner, recorder, UnrecordedAnalysisSteps.Instance)
            .Build(null, [], roots);

        Assert.Same(recorded, program);
        Assert.Equal(1, inner.Builds);
        Assert.Same(roots, inner.Roots);
        Assert.Equal([built], recorder.Recorded);
    }

    private static ReachableProgram Program() => new(null,
        ProgramCollections.EmptyDictionary<EntityKey, NetWasm.Compiler.ControlFlow.ManagedMethodBody>(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty,
        []);

    private sealed class FixedClosureBuilder(ReachableProgram program) : IReachabilityClosureBuilder
    {
        internal int Builds { get; private set; }
        internal ReachabilityRoots? Roots { get; private set; }

        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
            ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
        {
            Builds++;
            Roots = roots;
            return program;
        }
    }

    private sealed class CountingRecorder(ReachableProgram result) : IMethodFlowContributionRecorder
    {
        internal List<ReachableProgram> Recorded { get; } = [];

        public ReachableProgram Record(ReachableProgram program)
        {
            Recorded.Add(program);
            return result;
        }
    }
}
