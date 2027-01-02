// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static LocalValues.LocalValueFixtures;

public sealed class LoopTestSignerTests
{
    private const int Test = 6;

    // An unsigned test ahead of the loop, as a bounds check is, and the loop's own at 6.
    private static readonly CilMethodBody Body = Ints(new IntegerCode()
        .Load(0).Arg(0).Go(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "end").Op(CilOperation.Nop)
        .Label("head").Load(0).Arg(0).Go(CilOperation.BranchIfLessThanUnsigned, "head")
        .Label("end").Ld(0).Op(CilOperation.Return));

    private static CilMethodBody Signed(CilMethodBody body, KnownRanges ranges) =>
        new LoopTestSigner(new UnsignedLoopTestFinder(), Graphs, Stacks, ranges).Rewrite(body);

    private static IntegerRange?[] Compared(int? low, int? bound) =>
        [low is { } least ? new(least, 9) : null, bound is { } most ? new(most, 99) : null];

    [Fact]
    public void ALoopsTestOfValuesThatAreNotNegativeReadsTheirSigns()
    {
        var signed = Signed(Body, new(new() { [2] = Compared(0, 0), [Test] = Compared(0, 0) }));

        Assert.Equal(CilOperation.BranchIfLessThanSigned, signed.Instructions[Test].Operation);
        Assert.Equal(Body.Instructions[Test].Operand, signed.Instructions[Test].Operand);
        // Everything else is as it was, the test ahead of the loop included.
        Assert.Equal(Body.Instructions.RemoveAt(Test), signed.Instructions.RemoveAt(Test));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(null, 0)]
    [InlineData(0, null)]
    public void ATestOfAValueThatMayBeNegativeStays(int? low, int? bound) =>
        Assert.Same(Body, Signed(Body, new(new() { [Test] = Compared(low, bound) })));

    [Fact]
    public void ATestControlNeverReachesStays() => Assert.Same(Body, Signed(Body, new([])));

    [Fact]
    public void AMethodWithoutSuchALoopIsNotLookedInto()
    {
        var body = Ints(new IntegerCode().Ld(0).Op(CilOperation.Return));
        var ranges = new KnownRanges([]);

        Assert.Same(body, Signed(body, ranges));
        Assert.Equal(0, ranges.Runs);
    }
}
