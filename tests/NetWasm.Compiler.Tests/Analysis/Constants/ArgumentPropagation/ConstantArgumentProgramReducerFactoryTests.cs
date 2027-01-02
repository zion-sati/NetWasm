// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Contradictions;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ConstantArgumentProgramReducerFactoryTests
{
    [Fact]
    public void ComposesAReducerThatReducesAProgramWithNothingToPass()
    {
        var actors = new Nothing();

        var reducer = ConstantArgumentProgramReducerFactory.Create(actors, actors, actors, new RewrittenAnalyzer(), new MethodFacts(),
            new ReachingStores(StoredSlots.Arguments), new NoFields(), new RecordingContradictions(), new());

        Assert.Empty(reducer.Reduce(ConstantArgumentProgramReducerTests.Program(Echo(1)), ReachabilityRoots.Empty));
    }

    private sealed class Nothing : ICallArgumentConstantCollector, INonNullReturnFinder, IMethodSpecializer
    {
        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull) => [];

        public NonNullCalls Find(IReadOnlyList<ManagedMethodBody> bodies, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
            NonNullCalls.None;

        public CilMethodBody Rewrite(CilMethodBody body) => body;
    }
}
