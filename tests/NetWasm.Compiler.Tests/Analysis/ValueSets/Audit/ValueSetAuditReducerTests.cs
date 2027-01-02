// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Audit;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Audit;

public sealed class ValueSetAuditReducerTests
{
    private static readonly CilMethodBody Code = Body(Main, [], Op(CilOperation.Return)).Body;
    private static readonly CilMethodBody Stopped = Code with { MaxStack = 99 };

    // The widest scope is audited, and a body the generic cycle cutoff made is left as it is.
    [Fact]
    public void EveryBodyWithAStopIsRewrittenButACutOne()
    {
        var steps = new Steps(new(Main, Code, [new(0, "never")]),
            new(Take, Code with { GenericRecursion = new("M<List<List<int>>>", "aborted") }, [new(0, "never")]));
        var changes = new ValueSetAuditReducer(steps, steps, steps, steps).Reduce(ValidationTestData.Program(), ReachabilityRoots.Empty);
        Assert.Equal((Main.CanonicalName, Stopped), Assert.Single(changes) is var change ? (change.Key, change.Value) : default);
        Assert.Equal([ValueFlowScope.EnumsBooleansAndNull], steps.Scopes);
    }

    // The program may catch what a stop throws, so what the host calls checks for it where it returns: a body with a stop of its
    // own keeps both. A program without a stop needs no check.
    [Fact]
    public void WhatTheHostCallsChecksForACaughtStop()
    {
        var program = ValidationTestData.Program() with { EntryPoint = Main.Definition, Exports = [new("take", Take.Definition.Key)] };
        ManagedMethodBody[] bodies = [Body(Main, [], Op(CilOperation.Return)), Body(Take, [], Number(0), Op(CilOperation.Return)), Body(Make, [], Op(CilOperation.Return))];
        var steps = new Steps(new AuditedBody(Take, Code, [new(0, "never")])) { Bodies = [.. bodies] };
        var changes = new ValueSetAuditReducer(steps, steps, steps, steps).Reduce(program, ReachabilityRoots.Empty);
        Assert.Equal([(Main.CanonicalName, bodies[0].Body.MaxStack + 1000), (Take.CanonicalName, Stopped.MaxStack + 1000)],
            changes.Select(static change => (change.Key, change.Value.MaxStack)).OrderBy(static change => change.MaxStack));

        steps = new Steps() { Bodies = [.. bodies] };
        Assert.Empty(new ValueSetAuditReducer(steps, steps, steps, steps).Reduce(program, ReachabilityRoots.Empty));
    }

    private sealed class Steps(params AuditedBody[] audited) : IValueFlowRunner, IAuditStopFinder, IAuditStopInserter, IAuditReturnChecker
    {
        private static readonly ValueFlowResult Found = new(new ValueFlowGraph(), []);

        public ImmutableArray<ManagedMethodBody> Bodies { get; init; } = [];

        public ImmutableArray<ValueFlowScope> Scopes { get; private set; }

        public ValueFlowRuns Run(ReachableProgram program, ReachabilityRoots roots, ImmutableArray<ValueFlowScope> scopes)
        {
            Scopes = scopes;
            return new(Bodies, [Found]);
        }

        public ImmutableArray<AuditedBody> Find(ImmutableArray<ManagedMethodBody> bodies, ValueFlowResult found) =>
            ReferenceEquals(found, Found) ? [.. audited] : [];

        public CilMethodBody Insert(CilMethodBody body, ImmutableArray<AuditStop> stops) => Stopped;

        public CilMethodBody Check(CilMethodBody body) => body with { MaxStack = body.MaxStack + 1000 };
    }
}
