// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.RangeTests;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.Conditional;
using static NetWasm.Compiler.Tests.Analysis.RangeTests.RangeTestBodies;

namespace NetWasm.Compiler.Tests.Analysis.RangeTests;

public sealed class RangeTestRewriterTests
{
    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        Assert.Throws<ArgumentNullException>(() => new RangeTestRewriter(null!, new BranchEntryCounter(), new BodyProofCarrier()));
        Assert.Throws<ArgumentNullException>(() => new RangeTestRewriter(new RangeTestReader(Comparisons()), null!, new BodyProofCarrier()));
        Assert.Throws<ArgumentNullException>(() => new RangeTestRewriter(new RangeTestReader(Comparisons()), new BranchEntryCounter(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    // c >= '0' && c <= '9'  ->  c - '0' < 10, without a sign, at the end of the instructions it replaces.
    [Fact]
    public void TheDistanceFromTheLowerEndIsComparedOnceInPlace()
    {
        var body = Within('0', '9');

        var result = Rewriter().Rewrite(body);

        Assert.Equal(body.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset)),
            result.Instructions.Select(static instruction => (instruction.Offset, instruction.NextOffset)));
        Assert.Equal(
            [
                .. Enumerable.Repeat(Do(CilOperation.Nop), 6), X, Int('0'), Do(CilOperation.Subtract), Int(10),
                Do(CilOperation.CompareLessThanUnsigned), Return,
            ],
            Steps(result));
    }

    [Fact]
    public void ARangeFromZeroNeedsNoSubtraction() => Assert.Equal(
        [.. Enumerable.Repeat(Do(CilOperation.Nop), 8), X, Int(10), Do(CilOperation.CompareLessThanUnsigned), Return],
        Steps(Rewriter().Rewrite(Within(0, 9))));

    // if (x < 48 || x > 57) goto out, and if (x >= 48 && x <= 57) goto out.
    [Fact]
    public void TwoBranchesBecomeOneToTheSecondsTarget()
    {
        var target = new CilOperand.BranchTarget(7);
        CilMethodBody Branches(CilOperand first, CilOperation second) => Of(CliValueKind.I4, X, Int(48), (CilOperation.BranchIfLessThanSigned, first),
            X, Int(57), (second, target), Return, Return);

        Assert.Equal([Do(CilOperation.Nop), X, Int(48), Do(CilOperation.Subtract), Int(9), (CilOperation.BranchIfGreaterThanUnsigned, target), Return, Return],
            Steps(Rewriter().Rewrite(Branches(target, CilOperation.BranchIfGreaterThanSigned))));
        Assert.Equal([Do(CilOperation.Nop), X, Int(48), Do(CilOperation.Subtract), Int(10), (CilOperation.BranchIfLessThanUnsigned, target), Return, Return],
            Steps(Rewriter().Rewrite(Branches(new CilOperand.BranchTarget(6), CilOperation.BranchIfLessThanOrEqualSigned))));
    }

    // x < 48, x > 57 and x < 20 all leave: the middle one goes with the first.
    [Fact]
    public void AComparisonJoinsOneOther()
    {
        var target = new CilOperand.BranchTarget(10);
        var body = Of(CliValueKind.I4, X, Int(48), (CilOperation.BranchIfLessThanSigned, target), X, Int(57), (CilOperation.BranchIfGreaterThanSigned, target),
            X, Int(20), (CilOperation.BranchIfLessThanSigned, target), Return, Return);

        var result = Steps(Rewriter().Rewrite(body));

        Assert.Equal((CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfLessThanSigned), (result[5].Operation, result[8].Operation));
    }

    [Fact]
    public void TheProofsHoldForTheNewInstructions()
    {
        var body = Within('0', '9');
        body = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, [3]) };

        var result = Rewriter().Rewrite(body);

        Assert.Equal(result.Instructions, result.ArrayBoundsProof!.Instructions);
        Assert.Equal([3], result.ArrayBoundsProof.AccessOffsets);
    }

    [Theory]
    [InlineData(48, 57)]
    [InlineData(0, 9)]
    [InlineData(-20, 10)]
    [InlineData(-20, -10)]
    [InlineData(int.MinValue + 1, int.MaxValue - 1)]
    [InlineData(int.MaxValue - 2, int.MaxValue - 1)]
    public void SignedRangesAnswerAsTheTwoComparisonsDo(int low, int high)
    {
        int[] values = [low - 1, low, low + 1, high - 1, high, high + 1, 0, -1, 1, int.MinValue, int.MaxValue];
        foreach (var body in new[] { Within(low, high), Outside(low, high) })
        {
            var (before, after) = (Compile<Func<int, int, int>>(body), Compile<Func<int, int, int>>(Rewritten(body)));
            Assert.All(values, value => Assert.Equal(before(value, 0), after(value, 0)));
        }
    }

    [Theory]
    [InlineData(10u, 200u)]
    [InlineData(1u, uint.MaxValue - 1)]
    [InlineData(int.MaxValue, 0x8000_0001u)]
    public void UnsignedRangesAnswerAsTheTwoComparisonsDo(uint low, uint high)
    {
        var body = Of(CliValueKind.I4, X, Int(unchecked((int)low)), Do(CilOperation.CompareLessThanUnsigned), Int(unchecked((int)high)), X,
            Do(CilOperation.CompareLessThanUnsigned), Do(CilOperation.BitwiseOr), Return);
        var (before, after) = (Compile<Func<uint, uint, int>>(body), Compile<Func<uint, uint, int>>(Rewritten(body)));

        Assert.All([low - 1, low, low + 1, high - 1, high, high + 1, 0u, 1u, uint.MaxValue], value => Assert.Equal(before(value, 0), after(value, 0)));
    }

    [Theory]
    [InlineData(0, 5_000_000_000)]
    [InlineData(-5_000_000_000, 10)]
    [InlineData(long.MinValue + 1, long.MaxValue - 1)]
    public void LongRangesAnswerAsTheTwoComparisonsDo(long low, long high)
    {
        var body = Of(CliValueKind.I8, X, Long(low), Do(CilOperation.CompareLessThanSigned), X, Long(high), Do(CilOperation.CompareGreaterThanSigned),
            Do(CilOperation.BitwiseOr), Return);
        var (before, after) = (Compile<Func<long, long, int>>(body), Compile<Func<long, long, int>>(Rewritten(body)));

        Assert.All([low - 1, low, low + 1, high - 1, high, high + 1, 0, -1, long.MinValue, long.MaxValue], value => Assert.Equal(before(value, 0), after(value, 0)));
    }

    // Two tests in one body, with other code around them.
    [Fact]
    public void EveryTestIsReplaced()
    {
        var body = Of(CliValueKind.I4, [.. TwoBounds(48, 57), .. TwoBounds(97, 122), Do(CilOperation.BitwiseAnd), Return]);

        Assert.Equal(12, Rewriter().Rewrite(body).NonNopInstructionCount);
    }

    [Fact]
    public void ABodyWithoutATestStaysAsItIs()
    {
        var body = Of(CliValueKind.I4, X, Y, Do(CilOperation.BitwiseAnd), Return);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A path that reaches the second comparison has left its own value for the first.
    [Fact]
    public void ATestSomethingBranchesIntoStaysAsItIs()
    {
        var body = Of(CliValueKind.I4, [Y, Y, (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(6)), .. TwoBounds(48, 57), Do(CilOperation.BitwiseOr), Return]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    private static (CilOperation Operation, CilOperand Operand)[] Steps(CilMethodBody body) =>
        [.. body.Instructions.Select(static instruction => (instruction.Operation, instruction.Operand))];

    // x < low, x > high, or.
    private static (CilOperation, CilOperand)[] TwoBounds(int low, int high) =>
    [
        X, Int(low), Do(CilOperation.CompareLessThanSigned), X, Int(high), Do(CilOperation.CompareGreaterThanSigned), Do(CilOperation.BitwiseOr),
    ];

    private static CilMethodBody Outside(int low, int high) => Of(CliValueKind.I4, [.. TwoBounds(low, high), Return]);

    private static CilMethodBody Within(int low, int high) => Of(CliValueKind.I4,
        X, Int(low), Do(CilOperation.CompareLessThanSigned), Int(0), Do(CilOperation.CompareEqual),
        X, Int(high), Do(CilOperation.CompareGreaterThanSigned), Int(0), Do(CilOperation.CompareEqual), Do(CilOperation.BitwiseAnd), Return);

    private static CilMethodBody Rewritten(CilMethodBody body)
    {
        var result = Rewriter().Rewrite(body);
        Assert.NotSame(body, result);
        return result;
    }

    private static T Compile<T>(CilMethodBody body) where T : Delegate => new DesktopCilRunner().Compile<T>(body);

    private static RangeTestRewriter Rewriter() => new(new RangeTestReader(Comparisons()), new BranchEntryCounter(), new BodyProofCarrier());
}
