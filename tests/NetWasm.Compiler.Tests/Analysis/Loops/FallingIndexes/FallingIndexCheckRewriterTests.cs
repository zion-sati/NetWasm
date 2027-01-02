// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FallingIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FallingIndexes;

// `for (i = n - k; i >= m; i -= c) { check i < n; sum += i; }` over three locals: the sum, i and n, which the first argument gives.
public sealed class FallingIndexCheckRewriterTests
{
    private const int Sum = 0;
    private const int Index = 1;
    private const int Length = 2;
    private const int Other = 3;

    private static readonly IMethodRewriteRule Rule = FallingIndexRulesFactory.Create(new ControlFlowGraphBuilderFactory().Create(), enabled: true);

    private static IntegerCode Start(int below = 1) =>
        new IntegerCode().Arg(0).Store(Length).Load(Length).Ld(below).Op(CilOperation.Subtract).Store(Index);

    private static IntegerCode Check(IntegerCode code, int index = Index, int length = Length, CilOperation test = CilOperation.BranchIfLessThanUnsigned) =>
        code.Load(index).Load(length).Go(test, "in").Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label("in");

    private static IntegerCode Add(IntegerCode code) => code.Load(Sum).Load(Index).Op(CilOperation.Add).Store(Sum);

    private static IntegerCode Close(IntegerCode code, int step = 1, int least = 0) =>
        code.Load(Index).Ld(step).Op(CilOperation.Subtract).Store(Index)
            .Label("test").Load(Index).Ld(least).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "head").Load(Sum).Op(CilOperation.Return);

    private static IntegerCode Head(IntegerCode code) => code.Go(CilOperation.Branch, "test").Label("head").Op(CilOperation.Nop);

    private static CilMethodBody Body(IntegerCode code) => code.Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]);

    private static bool Checks(CilMethodBody body) => body.Instructions.Any(static instruction => instruction.Operation is
        CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.Throw);

    // Whatever the length is, a wrapped start among them, the sum is what it was with the check.
    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, 2)]
    [InlineData(3, 2, 0)]
    [InlineData(1, 1 << 30, 0)]
    [InlineData(int.MaxValue, 1 << 30, 0)]
    public void TheCheckOfAnIndexThatFallsFromBelowTheLengthGoes(int below, int step, int least)
    {
        var body = Body(Close(Add(Check(Head(Start(below)))), step, least));

        var rewritten = Rule.Rewrite(body);

        Assert.True(Checks(body));
        Assert.False(Checks(rewritten));
        int[] lengths = step == 1 << 30 ? [int.MinValue, int.MinValue + 1, -1, 0, 1, 7, int.MaxValue] : [-5, -1, 0, 1, 2, 3, 4, 9];
        Assert.All(lengths, length => Assert.Equal(IntegerCode.Run(body, length, 0, 0), IntegerCode.Run(rewritten, length, 0, 0)));
    }

    [Fact]
    public void ACheckThatBranchesToTheThrowGoesToo()
    {
        var body = Body(Close(Add(Head(Start()).Load(Index).Op(CilOperation.Nop).Load(Length).Go(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "out")))
            .Label("out").Op(CilOperation.LoadNull).Op(CilOperation.Throw));

        var rewritten = Rule.Rewrite(body);

        Assert.DoesNotContain(rewritten.Instructions, static instruction => instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualUnsigned);
        Assert.Equal(IntegerCode.Run(body, 9, 0, 0), IntegerCode.Run(rewritten, 9, 0, 0));
    }

    // What a caller holds on the stack stays there.
    [Fact]
    public void AValueHeldAcrossTheLoopStays()
    {
        var code = Add(Check(Head(Start().Arg(1))));
        var body = Body(code.Load(Index).Ld(1).Op(CilOperation.Subtract).Store(Index).Label("test").Load(Index).Ld(0)
            .Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "head").Load(Sum).Op(CilOperation.Add).Op(CilOperation.Return));

        var rewritten = Rule.Rewrite(body);

        Assert.False(Checks(rewritten));
        Assert.Equal(1010, IntegerCode.Run(rewritten, 5, 1000, 0));
    }

    internal static Dictionary<string, Func<IntegerCode>> Others() => new()
    {
        ["an index that starts at the length"] = () => Close(Add(Check(Head(Start(0))))),
        ["an index that falls below zero"] = () => Close(Add(Check(Head(Start()))), least: -1),
        ["a length the loop writes"] = () => Close(Add(Check(Head(Start()))).Arg(1).Store(Length)),
        ["an index the loop writes twice"] = () => Close(Add(Check(Head(Start()).Arg(1).Store(Index)))),
        ["an index whose address is taken"] = () => Close(Add(Check(Head(Start().Op(CilOperation.LoadLocalAddress, Index).Op(CilOperation.Pop))))),
        ["a length whose address is taken"] = () => Close(Add(Check(Head(Start().Op(CilOperation.LoadLocalAddress, Length).Op(CilOperation.Pop))))),
        ["another index"] = () => Close(Add(Check(Head(Start()), index: Other))),
        ["another length"] = () => Close(Add(Check(Head(Start()), length: Other))),
        ["a number in place of the index"] = () => Close(Add(Head(Start()).Ld(3).Load(Length).Go(CilOperation.BranchIfLessThanUnsigned, "in")
            .Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label("in"))),
        ["a number in place of the length"] = () => Close(Add(Head(Start()).Load(Index).Ld(3).Go(CilOperation.BranchIfLessThanUnsigned, "in")
            .Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label("in"))),
        ["a test with a sign"] = () => Close(Add(Check(Head(Start()), test: CilOperation.BranchIfLessThanSigned)).Load(Other).Load(Other)
            .Go(CilOperation.BranchIfLessThanUnsigned, "next").Label("next").Op(CilOperation.Nop)),
        ["a test another branch enters after its index"] = () => Close(Add(Head(Start()).Load(Other).Arg(1).Go(CilOperation.BranchIfTrue, "length").Op(CilOperation.Pop)
            .Load(Index).Label("length").Load(Length).Go(CilOperation.BranchIfLessThanUnsigned, "in").Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label("in"))),
        ["a length the loop's test reads first"] = () => Close(Add(Head(Start()).Go(CilOperation.BranchIfLessThanUnsigned, "in").Label("in").Op(CilOperation.Nop))),
        ["a test whose index was there before the loop's start"] = () => Close(Add(Head(Start()).Load(Length).Go(CilOperation.BranchIfLessThanUnsigned, "in")
            .Label("in").Op(CilOperation.Nop))),
        ["an index that rises"] = () => Add(Check(Head(Start()))).Load(Index).Ld(1).Op(CilOperation.Add).Store(Index)
            .Label("test").Load(Index).Ld(0).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "head").Load(Sum).Op(CilOperation.Return),
        ["a bound that is no number"] = () => Add(Check(Head(Start()))).Load(Index).Ld(1).Op(CilOperation.Subtract).Store(Index)
            .Label("test").Load(Index).Arg(1).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "head").Load(Sum).Op(CilOperation.Return),
    };

    public static TheoryData<string> OtherNames() => [.. Others().Keys];

    [Theory]
    [MemberData(nameof(OtherNames))]
    public void AnyOtherLoopKeepsItsCheck(string name)
    {
        var body = Body(Others()[name]());

        Assert.Same(body, Rule.Rewrite(body));
    }

    // The condition's reader says how low the index may be where the body runs.
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, true)]
    public void AnIndexThatMayBeBelowTheNumberKeepsItsCheck(int offset, bool keeps)
    {
        var body = Body(Close(Add(Check(Head(Start())))));
        var rule = new FallingIndexCheckRewriter(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
            new LowestAt(offset), new FallingIndexStartReader(), new AddressTakenVariableFinder(), new MethodRewriteSequence([]));

        Assert.Equal(keeps, ReferenceEquals(body, rule.Rewrite(body)));
    }

    private sealed class LowestAt(int offset) : IByRefLoopConditionReader
    {
        private readonly DescendingCounterConditionReader _reader =
            new(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition());

        public ByRefLoopCondition? Read(ByRefLoop loop) => _reader.Read(loop) is { } condition ? condition with { LowestOffset = offset } : null;
    }

    [Fact]
    public void AMethodWithAProtectedRegionStaysAsItIs()
    {
        var body = Close(Add(Check(Head(Start())))).Label("handler").Op(CilOperation.EndFinally)
            .Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4],
                code => [new(CilExceptionRegionKind.Finally, 0, 1, code["handler"], 1, null, null)]);

        Assert.Same(body, Rule.Rewrite(body));
    }

    [Fact]
    public void WithoutTheSettingNothingChanges()
    {
        var body = Body(Close(Add(Check(Head(Start())))));

        Assert.Same(body, FallingIndexRulesFactory.Create(new ControlFlowGraphBuilderFactory().Create(), enabled: false).Rewrite(body));
    }
}
