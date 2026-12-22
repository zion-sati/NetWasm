// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The ranges a comparison's or two-operand branch's operands hold come from one run of the range analysis over the
// method, at all its comparisons, the first time any are asked for; an instruction that compares nothing runs it not
// at all, and code control never reaches, operands of two sizes and operands that are not integers have none.
public sealed class ComparedValueRangesTests
{
    [Fact]
    public void BranchOperandsHaveTheirRanges()
    {
        var body = LoopFixture.Body(Masked().Op(CilOperation.LoadInt32, 100)
            .Branch(CilOperation.BranchIfLessThanOrEqualSigned, "done").Label("done").Op(CilOperation.LoadInt32, 0).Return());

        var found = Ranges(body, new Counting()).Find(LoopFixture.IndexOf(body, CilOperation.BranchIfLessThanOrEqualSigned));

        Assert.Equal((new IntegerRange(0, 15), new IntegerRange(100, 100)), found);
    }

    [Fact]
    public void ComparisonOperandsHaveTheirRanges()
    {
        var body = LoopFixture.Body(Masked(new CilBuilder().Op(CilOperation.LoadInt32, -3))
            .Op(CilOperation.CompareGreaterThanSigned).Return());

        var found = Ranges(body, new Counting()).Find(LoopFixture.IndexOf(body, CilOperation.CompareGreaterThanSigned));

        Assert.Equal((new IntegerRange(-3, -3), new IntegerRange(0, 15)), found);
    }

    [Fact]
    public void AnalysisRunsOnceForEveryComparison()
    {
        var body = LoopFixture.Body(Masked().Op(CilOperation.LoadInt32, 100).Op(CilOperation.CompareLessThanSigned)
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfEqual, "done").Label("done").Op(CilOperation.LoadInt32, 0)
            .Return());
        var counting = new Counting();
        var ranges = Ranges(body, counting);

        var first = ranges.Find(LoopFixture.IndexOf(body, CilOperation.CompareLessThanSigned));
        var second = ranges.Find(LoopFixture.IndexOf(body, CilOperation.BranchIfEqual));

        Assert.Equal((new IntegerRange(0, 15), new IntegerRange(100, 100)), first);
        Assert.Equal((new IntegerRange(0, 1), new IntegerRange(1, 1)), second);
        Assert.Equal(1, counting.Runs);
        Assert.Equal(
            [body.Instructions[LoopFixture.IndexOf(body, CilOperation.CompareLessThanSigned)].Offset,
             body.Instructions[LoopFixture.IndexOf(body, CilOperation.BranchIfEqual)].Offset],
            counting.Offsets.Order());
    }

    [Fact]
    public void InstructionThatComparesNothingRunsNothing()
    {
        var body = LoopFixture.Body(Masked().Op(CilOperation.LoadInt32, 100).Op(CilOperation.CompareLessThanSigned).Return());
        var counting = new Counting();

        Assert.Null(Ranges(body, counting).Find(LoopFixture.IndexOf(body, CilOperation.BitwiseAnd)));
        Assert.Equal(0, counting.Runs);
    }

    [Fact]
    public void ComparisonControlNeverReachesHasNone()
    {
        var body = LoopFixture.Body(Masked(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return())
            .Op(CilOperation.LoadInt32, 100).Op(CilOperation.CompareLessThanSigned).Return());

        Assert.Null(Ranges(body, new Counting()).Find(LoopFixture.IndexOf(body, CilOperation.CompareLessThanSigned)));
    }

    [Fact]
    public void OperandsOfOneSizeHaveRangesAndOfTwoSizesNone()
    {
        var body = LoopFixture.Body(Masked().Op(CilOperation.ConvertInt64).Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(100))
            .Op(CilOperation.CompareLessThanSigned).Return());
        var mixed = LoopFixture.Body(Masked().Op(CilOperation.ConvertNativeInt).Op(CilOperation.LoadInt32, 100)
            .Op(CilOperation.CompareLessThanSigned).Return());

        Assert.Equal((new IntegerRange(0, 15), new IntegerRange(100, 100)),
            Ranges(body, new Counting()).Find(LoopFixture.IndexOf(body, CilOperation.CompareLessThanSigned)));
        Assert.Null(Ranges(mixed, new Counting()).Find(LoopFixture.IndexOf(mixed, CilOperation.CompareLessThanSigned)));
    }

    [Fact]
    public void FloatingOperandsHaveNone()
    {
        var body = LoopFixture.Body(new CilBuilder().Op(CilOperation.LoadFloat64, new CilOperand.ConstantF8(1))
            .Op(CilOperation.LoadFloat64, new CilOperand.ConstantF8(2)).Op(CilOperation.CompareLessThanSigned).Return());

        Assert.Null(Ranges(body, new Counting()).Find(LoopFixture.IndexOf(body, CilOperation.CompareLessThanSigned)));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var body = LoopFixture.Body(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return());
        var factory = new ComparedValueRangesFactory(new Counting());

        Assert.Throws<ArgumentNullException>(() => factory.Create(null!, LoopFixture.Validated(LoopFixture.Method(body))));
        Assert.Throws<ArgumentNullException>(() => factory.Create(body, null!));
    }

    // arg0 & 15, in 0 to 15.
    private static CilBuilder Masked() => Masked(new CilBuilder());

    private static CilBuilder Masked(CilBuilder code) =>
        code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 15).Op(CilOperation.BitwiseAnd);

    private static IComparedValueRanges Ranges(CilMethodBody body, Counting analysis) =>
        new ComparedValueRangesFactory(analysis).Create(body, LoopFixture.Validated(LoopFixture.Method(body)));

    // The range analysis, counting its runs and keeping the offsets the last one was asked for.
    private sealed class Counting : IIntegerRangeAnalysis
    {
        private readonly IntegerRangeAnalysis _ranges =
            IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new NoCalls()), NoDeclaredValueRanges.Instance);

        public int Runs { get; private set; }

        public IReadOnlySet<int> Offsets { get; private set; } = new HashSet<int>();

        public IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>> StacksAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
        {
            Runs++;
            Offsets = offsets;
            return _ranges.StacksAt(controlFlow, offsets);
        }
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
