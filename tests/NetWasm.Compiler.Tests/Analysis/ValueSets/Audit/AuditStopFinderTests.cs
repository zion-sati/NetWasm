// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Audit;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Audit;

public sealed class AuditStopFinderTests
{
    private static readonly ManagedMethodBody Runs = Body(Main, [], Number(1), Op(CilOperation.Pop), Op(CilOperation.Return));
    private static readonly ManagedMethodBody Unreached = Body(Take, [], Number(1), Op(CilOperation.Return));
    private static readonly WithheldArm Fourth = new(8, 2, ValueSet.Of(3), ValueSet.Of(4));

    [Fact]
    public void AMethodNothingReachedStopsAtItsStart()
    {
        var audited = Assert.Single(Find());
        Assert.Equal((Take, Unreached.Body), (audited.Method, audited.Body));
        Assert.Equal(new AuditStop(0, $"NetWasm value set audit: {Take.CanonicalName} runs, and no call of it was found"), Assert.Single(audited.Stops));
    }

    // Two sides that lead to one block stop there once, and name both.
    [Fact]
    public void AReachedMethodStopsWhereAWithheldSideLeads()
    {
        var found = Find(Fourth, new(12, 2, ValueSet.Of(3), ValueSet.Of(5)), new(16, 1, ValueSet.Of(0), ValueSet.Of(1)));
        Assert.Equal([Main, Take], found.Select(static audited => audited.Method));
        Assert.Equal(
        [
            new(2, $"NetWasm value set audit: {Main.CanonicalName} takes its branch at 0008 for {{4}}, where only {{3}} was found or " +
                "its branch at 000c for {5}, where only {3} was found"),
            new(1, $"NetWasm value set audit: {Main.CanonicalName} takes its branch at 0010 for {{1}}, where only {{0}} was found"),
        ], found[0].Stops);
    }

    [Fact]
    public void TheRunIsRequired() => Assert.Throws<ArgumentNullException>(() => new AuditStopFinder(new Arms([]), new Rests([])).Find([], null!));

    // The code after an instruction that never ends is audited where it would start.
    [Fact]
    public void AReachedMethodStopsAfterAnInstructionThatNeverEnds()
    {
        var found = new AuditStopFinder(new Arms([]), new Rests([new(1, new(ValueSource.Object, ValueSet.Of(1)), LeavesValue: false)]))
            .Find([Runs], new(new ValueFlowGraph(), [new(Runs, new([]), [true])]));
        Assert.Equal([new(1, $"NetWasm value set audit: {Main.CanonicalName} runs on after 0001, which nothing found lets end") { After = true }],
            Assert.Single(found).Stops);
    }

    private static ImmutableArray<AuditedBody> Find(params WithheldArm[] arms) => new AuditStopFinder(new Arms([.. arms]), new Rests([]))
        .Find([Runs, Unreached], new(new ValueFlowGraph(), [new(Runs, new([]), [true])]));

    private sealed class Rests(ImmutableArray<ValueEnding> rests) : IWithheldRestFinder
    {
        public ImmutableArray<ValueEnding> Find(ValueFlowMethod method) => rests;
    }

    private sealed class Arms(ImmutableArray<WithheldArm> arms) : IWithheldArmFinder
    {
        public ImmutableArray<WithheldArm> Find(ValueFlowMethod method, ValueFlowGraph graph) => arms;
    }
}
