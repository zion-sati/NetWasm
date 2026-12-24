// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class RewrittenCallReaderTests
{
    [Fact]
    public void AnalyzesOpensCollectsResolvesAndKeepsWhatWasRemoved()
    {
        var body = Echo(1);
        var log = new List<string>();
        var actors = new Recorded(log);
        var started = new MethodCalls(body, [], Targets());
        var reach = new CallReach(Places(body.Method), [false], Sites());
        var reader = new RewrittenCallReader(new RewrittenAnalyzer(log), actors, actors, actors, actors);

        var read = reader.Read(started, body.Body, reach, NonNullCalls.None);

        Assert.Equal(["analyze", "open", "collect", "resolve", "keep"], log);
        Assert.Same(actors.Result, read);
        Assert.Same(started, actors.Started);
        Assert.Same(actors.Collected, actors.Rewritten!.Body);
        Assert.Equal(actors.Arguments, actors.Rewritten.Calls);
        Assert.Same(actors.Reached, actors.Rewritten.Targets);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var actors = new Recorded([]);
        var analyzer = new RewrittenAnalyzer();
        Assert.Throws<ArgumentNullException>(() => new RewrittenCallReader(null!, actors, actors, actors, actors));
        Assert.Throws<ArgumentNullException>(() => new RewrittenCallReader(analyzer, null!, actors, actors, actors));
        Assert.Throws<ArgumentNullException>(() => new RewrittenCallReader(analyzer, actors, null!, actors, actors));
        Assert.Throws<ArgumentNullException>(() => new RewrittenCallReader(analyzer, actors, actors, null!, actors));
        Assert.Throws<ArgumentNullException>(() => new RewrittenCallReader(analyzer, actors, actors, actors, null!));
    }

    private sealed class Recorded(List<string> log) : IInlinedMethodOpener, ICallArgumentConstantCollector, ICallReachResolver,
        IRemovedCallKeeper
    {
        public ImmutableArray<ConstantCallEvaluation> Arguments { get; } = [Call(Static(2))];
        public int[]?[] Reached { get; } = [null];
        public MethodCalls Result { get; } = new(Echo(9), [], []);
        public ManagedMethodBody? Collected { get; private set; }
        public MethodCalls? Started { get; private set; }
        public MethodCalls? Rewritten { get; private set; }

        public void Open(bool[] open, MethodPlaces places, ManagedMethodBody body) => log.Add("open");

        public ImmutableArray<ConstantCallEvaluation> Collect(ManagedMethodBody method, NonNullCalls nonNull)
        {
            log.Add("collect");
            Collected = method;
            return Arguments;
        }

        public int[]?[] Resolve(CallReach reach, ImmutableArray<ConstantCallEvaluation> calls)
        {
            log.Add("resolve");
            return Reached;
        }

        public MethodCalls Keep(MethodCalls started, MethodCalls rewritten)
        {
            log.Add("keep");
            (Started, Rewritten) = (started, rewritten);
            return Result;
        }
    }
}
