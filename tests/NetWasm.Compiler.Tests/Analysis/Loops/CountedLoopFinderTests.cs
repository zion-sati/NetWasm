// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The innermost loops the quiet prover passes, with their counters, for those that have any.
public sealed class CountedLoopFinderTests
{
    private static readonly InnermostLoop Quiet = new(1, 2, 1, []);
    private static readonly InnermostLoop Loud = new(3, 4, 3, []);
    private static readonly InnermostLoop Uncounted = new(5, 6, 5, []);
    private static readonly LoopCounter Counter = new(0, 1, 2, 1);

    [Fact]
    public void KeepsQuietLoopsWithCounters()
    {
        var body = Body([], Op(CilOperation.Return));
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        var addressed = ImmutableHashSet.Create((false, 7));
        var counters = new Counters(addressed);

        var loops = new CountedLoopFinder(new Loops(layout), new Prover(body), counters).Find(body, layout, addressed);

        var loop = Assert.Single(loops);
        Assert.Equal(Quiet, loop.Loop);
        Assert.Equal([Counter], loop.Counters);
        Assert.Equal([1, 5], counters.Heads);
    }

    [Fact]
    public void CollaboratorsAndArgumentsAreRequired()
    {
        var body = Body([], Op(CilOperation.Return));
        var layout = new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);
        var addressed = ImmutableHashSet<(bool, int)>.Empty;
        var finder = new CountedLoopFinder(new Loops(layout), new Prover(body), new Counters(addressed));

        Assert.Throws<ArgumentNullException>(() => new CountedLoopFinder(null!, new Prover(body), new Counters(addressed)));
        Assert.Throws<ArgumentNullException>(() => new CountedLoopFinder(new Loops(layout), null!, new Counters(addressed)));
        Assert.Throws<ArgumentNullException>(() => new CountedLoopFinder(new Loops(layout), new Prover(body), null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, layout, addressed));
        Assert.Throws<ArgumentNullException>(() => finder.Find(body, null!, addressed));
    }

    private sealed class Loops(MethodBranchLayout layout) : IInnermostLoopFinder
    {
        public ImmutableArray<InnermostLoop> Find(MethodBranchLayout given) =>
            ReferenceEquals(given, layout) ? [Quiet, Loud, Uncounted] : throw new InvalidOperationException();
    }

    private sealed class Prover(CilMethodBody body) : IQuietLoopProver
    {
        public bool Proves(ImmutableArray<CilInstruction> instructions, int head, int back) =>
            instructions == body.Instructions ? head != Loud.Head : throw new InvalidOperationException();
    }

    private sealed class Counters(IReadOnlySet<(bool Argument, int Index)> expected) : ILoopCounterFinder
    {
        public List<int> Heads { get; } = [];

        public ImmutableArray<LoopCounter> Find(
            CilMethodBody body, MethodBranchLayout layout, int head, int back, IReadOnlySet<(bool Argument, int Index)> addressed)
        {
            if (!ReferenceEquals(addressed, expected)) throw new InvalidOperationException();
            Heads.Add(head);
            return head == Quiet.Head ? [Counter] : [];
        }
    }
}
