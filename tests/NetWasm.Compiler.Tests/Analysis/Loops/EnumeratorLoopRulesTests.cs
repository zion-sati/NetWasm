// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static Fusion.ShownBodies;
using static LocalValues.LocalValueFixtures;

// The rules together, over the loop that a query with an index leaves of an array's enumerator.
public sealed class EnumeratorLoopRulesTests
{
    private const int Counter = 0, Next = 1, Count = 2, Sum = 3;

    private static IMethodRewriteRule Rules(bool enabled = true) => EnumeratorLoopRulesFactory.Create(Graphs, Stacks, new Calls(), new MethodRewriteSequence([]),
        [new UnreachedStoreRewriter(Graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder())], enabled);

    // for (counter = -1, count = first; (uint)(next = counter + 1) < (uint)bound;) { counter = next; count = checked(count + 1); sum += count }
    private static CilMethodBody Loop(int first, int? bound = null) => Ints(new IntegerCode()
        .Ld(-1).Store(Counter).Ld(first).Store(Count).Ld(0).Store(Sum).Go(CilOperation.Branch, "test")
        .Label("head").Load(Next).Store(Counter).Load(Count).Ld(1).Op(CilOperation.AddChecked).Store(Count)
        .Load(Sum).Load(Count).Op(CilOperation.Add).Store(Sum)
        .Label("test").Load(Counter).Ld(1).Op(CilOperation.Add).Store(Next)
        .Load(Next).Op(bound is null ? CilOperation.LoadArgument : CilOperation.LoadInt32, bound is { } fixedBound ? new CilOperand.ConstantI4(fixedBound) : new CilOperand.Index(0))
        .Go(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "exit").Go(CilOperation.Branch, "head")
        .Label("exit").Load(Sum).Op(CilOperation.Return));

    [Fact]
    public void TheIndexIsReadAsTheCounter()
    {
        var body = Loop(-1);
        var rewritten = Rules().Rewrite(body);

        IntegerCode.Validate(rewritten);
        Assert.Contains("LoadLocal:3 LoadLocal:0 Add StoreLocal:3", Show(rewritten), StringComparison.Ordinal);
        for (var a = 0; a < 9; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0), IntegerCode.Run(rewritten, a, 0, 0));
    }

    // Below a bound that is not negative, the loop's test reads signs, and the count, which always fits, is gone with its check.
    [Fact]
    public void ALoopBelowAKnownBoundIsACountedLoop()
    {
        var body = Loop(-1, bound: 20);
        var rewritten = Rules().Rewrite(body);

        IntegerCode.Validate(rewritten);
        Assert.Contains("BranchIfLessThanSigned", Show(rewritten), StringComparison.Ordinal);
        Assert.DoesNotContain("AddChecked", Show(rewritten), StringComparison.Ordinal);
        Assert.DoesNotContain("Unsigned", Show(rewritten), StringComparison.Ordinal);
        Assert.Equal(IntegerCode.Run(body, 0, 0, 0), IntegerCode.Run(rewritten, 0, 0, 0));
    }

    [Fact]
    public void ALoopWithoutACountIsACountedLoop()
    {
        var body = Ints(new IntegerCode().Ld(-1).Store(Counter).Ld(0).Store(Sum).Go(CilOperation.Branch, "test")
            .Label("head").Load(Next).Store(Counter).Load(Sum).Load(Next).Op(CilOperation.Add).Store(Sum)
            .Label("test").Load(Counter).Ld(1).Op(CilOperation.Add).Store(Next)
            .Load(Next).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "exit").Go(CilOperation.Branch, "head")
            .Label("exit").Load(Sum).Op(CilOperation.Return));
        var rewritten = Rules().Rewrite(body);

        IntegerCode.Validate(rewritten);
        Assert.Contains("BranchIfLessThanUnsigned->", Show(rewritten), StringComparison.Ordinal);
        Assert.DoesNotContain(":1", Show(rewritten), StringComparison.Ordinal);
        for (var a = 0; a < 9; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0), IntegerCode.Run(rewritten, a, 0, 0));
    }

    [Fact]
    public void RulesThatAreOffLeaveTheLoop()
    {
        var body = Loop(-1);

        Assert.Same(body, Rules(enabled: false).Rewrite(body));
    }

    // The count passes the largest int three elements in, which throws there as before.
    [Fact]
    public void AnIndexThatOverflowsStillThrows()
    {
        var body = Loop(int.MaxValue - 3);
        var rewritten = Rules().Rewrite(body);

        IntegerCode.Validate(rewritten);
        Assert.Contains("AddChecked", Show(rewritten), StringComparison.Ordinal);
        for (var a = 0; a < 6; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0) >= 1_000_000, IntegerCode.Run(rewritten, a, 0, 0) >= 1_000_000);
        for (var a = 0; a < 4; a++) Assert.Equal(IntegerCode.Run(body, a, 0, 0), IntegerCode.Run(rewritten, a, 0, 0));
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
