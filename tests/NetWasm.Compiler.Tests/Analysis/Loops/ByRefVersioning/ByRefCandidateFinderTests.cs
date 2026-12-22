// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Arrays;
using static NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning.ByRefFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefCandidateFinderTests
{
    private static readonly List<ByRefRead> OneRead = [new(5, 7, null, 0)];

    [Fact]
    public void FindsALoopItsReaderProvesAndItsReads()
    {
        var found = Assert.Single(Find(Loop()));

        Assert.Equal((3, 15, 17), (found.Head, found.Condition, found.Back));
        Assert.Empty(found.Entries);
        Assert.Equal(OneRead, found.Reads);
        Assert.Empty(found.Inners);
    }

    [Fact]
    public void KeepsTheOtherWaysIntoTheCondition()
    {
        var code = Loop().SetItem(0, Jump(CilOperation.BranchIfTrue, 15) with { Offset = 0, NextOffset = 1 });

        Assert.Equal([0], Assert.Single(Find(code)).Entries);
    }

    [Theory]
    [InlineData("no reads")]
    [InlineData("a shape the reader cannot read")]
    [InlineData("a counter that is no integer")]
    [InlineData("an addressed counter")]
    [InlineData("a counter written twice")]
    [InlineData("a way into the body")]
    [InlineData("no jump into the loop")]
    [InlineData("a jump past the loop")]
    [InlineData("a loop past the copy budget")]
    public void RefusesALoopItCannotVersion(string shape)
    {
        var code = shape switch
        {
            "an addressed counter" => Loop(I(CilOperation.LoadLocalAddress, 0), I(CilOperation.Pop), Call(Add)),
            "a counter written twice" => Loop(I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, 0), Call(Add)),
            "a way into the body" => Loop().SetItem(0, Jump(CilOperation.BranchIfTrue, 5) with { Offset = 0, NextOffset = 1 }),
            "no jump into the loop" => Loop().SetItem(2, I(CilOperation.Nop) with { Offset = 2, NextOffset = 3 }),
            "a jump past the loop" => Loop().SetItem(2, Jump(CilOperation.Branch, 19) with { Offset = 2, NextOffset = 3 }),
            "a loop past the copy budget" => Loop([.. Enumerable.Repeat(I(CilOperation.LoadLocal, 1), ArrayLoopVersioner.LoopInstructionBudget)]),
            _ => Loop(),
        };
        var locals = shape == "a counter that is no integer" ? new[] { CliValueKind.ManagedAddress, CliValueKind.I4 } : [];

        Assert.Empty(Find(code, locals,
            reads: shape == "no reads" ? [] : null,
            conditions: shape == "a shape the reader cannot read" ? new Conditions(static _ => null) : null));
    }

    // A bound is constants, and variables the loop neither writes nor lends, added, subtracted and converted.
    [Theory]
    [InlineData("nop, constant", true)]
    [InlineData("argument, constant, add, convert", true)]
    [InlineData("argument, constant, subtract, native", true)]
    [InlineData("written local", false)]
    [InlineData("add", false)]
    [InlineData("convert", false)]
    [InlineData("multiply", false)]
    [InlineData("constant, constant", false)]
    public void RequiresABoundTheLoopLeavesAlone(string bound, bool fixedBound)
    {
        ImmutableArray<CilInstruction> expression = [.. bound.Split(", ").Select(static word => word switch
        {
            "nop" => I(CilOperation.Nop),
            "constant" => I(CilOperation.LoadInt32, 1),
            "argument" => I(CilOperation.LoadArgument, 1),
            "written local" => I(CilOperation.LoadLocal, 1),
            "add" => I(CilOperation.Add),
            "subtract" => I(CilOperation.Subtract),
            "convert" => I(CilOperation.ConvertInt32),
            "native" => I(CilOperation.ConvertNativeInt),
            _ => I(CilOperation.Multiply),
        })];
        var code = Loop();

        var found = Find(code, conditions: new Conditions(loop => Counted(code) with { Bound = expression }));

        Assert.Equal(fixedBound ? 1 : 0, found.Count);
    }

    // 0 ldc 0, 1 stloc 0, 2 br 17; the outer loop from 3 holds the inner one from 6 with its condition at 10 and its back
    // edge at 12; the outer update is 13 to 16, its condition 17 and its back edge 19.
    [Theory]
    [InlineData("carried", true, 1)]
    [InlineData("not carried", true, 1)]
    [InlineData("carried", false, 1)]
    public void AHoldingLoopTakesTheReadsItCarries(string carried, bool twin, int count)
    {
        var code = Numbered(
            I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, 0), Jump(CilOperation.Branch, 17),
            I(CilOperation.LoadInt32, 0), I(CilOperation.StoreLocal, 1), Jump(CilOperation.Branch, 10),
            I(CilOperation.LoadLocal, 1), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, 1),
            I(CilOperation.LoadLocal, 1), I(CilOperation.LoadArgument, 1), Jump(CilOperation.BranchIfLessThanSigned, 6),
            I(CilOperation.LoadLocal, 0), I(CilOperation.LoadInt32, 1), I(CilOperation.Add), I(CilOperation.StoreLocal, 0),
            I(CilOperation.LoadLocal, 0), I(CilOperation.LoadArgument, 1), Jump(CilOperation.BranchIfLessThanSigned, 3),
            I(CilOperation.Return));
        var conditions = new Conditions(loop => new(loop.Head == 3 ? 0 : 1, 0, 0, loop.Head, loop.Condition,
            [I(CilOperation.LoadArgument, 1)], [], 0, [], 0, []));
        var reads = new Reads(range => range.Counter == 1 ? OneRead : []);
        var fallback = twin ? new Fallbacks(I(CilOperation.Return)) : new Fallbacks();

        var found = Find(code, conditions: conditions, finder: reads, fallback: fallback,
            carried: new Carried(carried == "carried"));

        // The outer loop takes the inner one's place only where it carries its reads and a failed test runs elsewhere.
        var candidate = Assert.Single(found);
        Assert.Equal(count, found.Count);
        Assert.Equal(carried == "carried" && twin ? 3 : 6, candidate.Head);
        Assert.Equal(carried == "carried" && twin ? 1 : 0, candidate.Inners.Count);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var (conditions, fallback, reads, carried) = (new Conditions(static _ => null), new Fallbacks(), new Reads(static _ => []), new Carried(false));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(null!, fallback, reads, carried, new ByRefLoopEntryFinder(), new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(conditions, null!, reads, carried, new ByRefLoopEntryFinder(), new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(conditions, fallback, null!, carried, new ByRefLoopEntryFinder(), new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(conditions, fallback, reads, null!, new ByRefLoopEntryFinder(), new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(conditions, fallback, reads, carried, null!, new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => new ByRefCandidateFinder(conditions, fallback, reads, carried, new ByRefLoopEntryFinder(), null!));
    }

    private static List<ByRefCandidate> Find(
        ImmutableArray<CilInstruction> code,
        CliValueKind[]? locals = null,
        List<ByRefRead>? reads = null,
        IByRefLoopConditionReader? conditions = null,
        IByRefReadFinder? finder = null,
        ILoopVersionFallback? fallback = null,
        ICarriedReadCollector? carried = null)
    {
        var body = Body(code, locals ?? []);
        return new ByRefCandidateFinder(
            conditions ?? new Conditions(loop => Counted(code)),
            fallback ?? new Fallbacks(),
            finder ?? new Reads(range => reads ?? OneRead),
            carried ?? new Carried(false), new ByRefLoopEntryFinder(), new AddressTakenVariableFinder()).Find(body, Indices(body), Targets(body));
    }

    private sealed class Conditions(Func<ByRefLoop, ByRefLoopCondition?> read) : IByRefLoopConditionReader
    {
        public ByRefLoopCondition? Read(ByRefLoop loop) => read(loop);
    }

    private sealed class Reads(Func<ByRefLoopCondition, List<ByRefRead>> find) : IByRefReadFinder
    {
        public List<ByRefRead> Find(
            CilMethodBody body, ByRefLoopCondition range, List<(bool Argument, int Index)> stores,
            HashSet<(bool Argument, int Index)> addressed, HashSet<int> targets, (int Target, int Source)[] branches) => find(range);
    }

    // Carries every candidate found so far, or none.
    private sealed class Carried(bool carries) : ICarriedReadCollector
    {
        public List<(ByRefCandidate Candidate, List<ByRefInnerReads> Inners)>? Collect(
            ImmutableArray<CilInstruction> instructions, List<ByRefCandidate> candidates, int head, int back,
            ByRefLoopCondition range, List<(int Target, int Source)> nested, HashSet<(bool Argument, int Index)> written,
            HashSet<int> targets) =>
            carries
                ? [.. candidates.Select(static candidate => (candidate, new List<ByRefInnerReads> { new(candidate.Counter, candidate.Reads, 0) }))]
                : null;
    }
}
