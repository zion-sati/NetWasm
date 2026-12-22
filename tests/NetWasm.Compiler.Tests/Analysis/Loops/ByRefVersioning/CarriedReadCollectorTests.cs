// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class CarriedReadCollectorTests
{
    // 0 nop, 1 ldc 0, 2 stloc 2, 3 br, 4 ldarg 0, 5 ldloc 2, 6 blt, 7 nop, 8 nop, 9 nop.
    private static readonly ImmutableArray<CilInstruction> Code = Numbered(
        I(CilOperation.Nop), I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, 2), Jump(CilOperation.Branch, 5),
        I(CilOperation.LoadArgument, 0), I(CilOperation.LoadLocal, 2), Jump(CilOperation.BranchIfTrue, 4),
        I(CilOperation.Nop), I(CilOperation.Nop), I(CilOperation.Nop));

    private static readonly ByRefLoopCondition Outer = Range(0, []);

    [Fact]
    public void CarriesAHeldLoopsReadsWithTheConstantItsCounterStartsAt()
    {
        var earlier = new ByRefInnerReads(Range(3, []), [], 1);
        var held = Candidate(Range(2, [I(CilOperation.LoadLocal, 2)]), inners: [earlier]);

        var carried = Collect([held, Candidate(Range(2, []), head: 8, back: 9)], nested: [(4, 6)], written: [(false, 2)]);

        var (candidate, inners) = Assert.Single(carried!);
        Assert.Same(held, candidate);
        Assert.Equal([new ByRefInnerReads(held.Counter, held.Reads, 0), earlier], inners);
    }

    [Theory]
    [InlineData("an edge before the reads")]
    [InlineData("an edge after the reads")]
    [InlineData("another way in")]
    [InlineData("no constant start")]
    [InlineData("a range the outer loop writes")]
    [InlineData("a reference the outer loop writes")]
    public void RefusesAHeldLoopItCannotCarry(string shape)
    {
        var held = shape switch
        {
            "another way in" => Candidate(Range(2, []), entries: [0]),
            "no constant start" => Candidate(Range(1, [])),
            "a range the outer loop writes" => Candidate(Range(2, [I(CilOperation.LoadLocal, 1)])),
            _ => Candidate(Range(2, [])),
        };
        (int, int)[] nested = shape switch
        {
            "an edge before the reads" => [(1, 6)],
            "an edge after the reads" => [(4, 9)],
            _ => [(4, 6)],
        };

        Assert.Null(Collect([held], [.. nested], shape == "a reference the outer loop writes" ? [(true, 0)] : [(false, 1)]));
    }

    private static List<(ByRefCandidate Candidate, List<ByRefInnerReads> Inners)>? Collect(
        List<ByRefCandidate> candidates, List<(int Target, int Source)> nested, HashSet<(bool, int)> written) =>
        new CarriedReadCollector(new CounterInitialValueReader()).Collect(Code, candidates, head: 0, back: 9, Outer, nested, written, []);

    private static ByRefCandidate Candidate(
        ByRefLoopCondition range, int head = 4, int back = 6, List<int>? entries = null, List<ByRefInnerReads>? inners = null) =>
        new(head, head + 1, back, range, entries ?? [], [new(4, 5, null, 0)], inners ?? []);

    private static ByRefLoopCondition Range(int counter, ImmutableArray<CilInstruction> lowest) =>
        new(counter, 0, 0, 2, 9, [], lowest, 0, [], 0, []);
}
