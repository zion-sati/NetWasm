// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

public sealed class IterationLimitReaderTests
{
    public static TheoryData<string, long?> Loops() => new()
    {
        { "ten", 10 },
        { "ten and one more", 11 },
        { "what fours leave", 3 },
        { "from two, what fours leave", 1 },
        { "never", -4 },
        { "an argument's", int.MaxValue },
        { "an argument's from an argument", (long)int.MaxValue - int.MinValue },
        { "until it is ten", null },
        { "not reached", null },
    };

    [Theory]
    [MemberData(nameof(Loops))]
    public void TheEndsHighestLessTheCountersFirstIsTheLimit(string loop, long? limit)
    {
        // Local 0 counts the first loop's fours down, local 1 is the counter.
        var code = new CilBuilder().Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 0);
        var body = LoopFixture.Body(loop switch
        {
            "ten" => Counted(code, Constant(0), Constant(10)),
            "ten and one more" => Counted(code, Constant(0), Constant(10), CilOperation.BranchIfLessThanOrEqualSigned),
            "what fours leave" => Counted(Fours(code), Constant(0), End),
            "from two, what fours leave" => Counted(Fours(code), Constant(2), End),
            "never" => Counted(code, Constant(4), Constant(0)),
            "an argument's" => Counted(code, Constant(0), End),
            "an argument's from an argument" => Counted(code, static code => code.Local(CilOperation.LoadArgument, 1), End),
            "until it is ten" => Counted(code, Constant(0), Constant(10), CilOperation.BranchIfNotEqual),
            _ => Counted(code.Op(CilOperation.LoadInt32, 0).Return(), Constant(0), Constant(10)),
        });

        Assert.Equal(limit, Factory(new Counting()).Create(body).Read(Test(body) - 5, Test(body)));
    }

    // Building the graph and running the analysis cost more than the reading, and most methods have no loop to ask about.
    [Fact]
    public void TheRangesAreFoundOnceAndOnlyWhenAsked()
    {
        var body = LoopFixture.Body(Counted(new CilBuilder(), Constant(0), Constant(10)));
        var ranges = new Counting();

        var limits = Factory(ranges).Create(body);
        Assert.Equal(0, ranges.Created);
        Assert.Equal((10, 10), (limits.Read(Test(body) - 5, Test(body)), limits.Read(Test(body) - 5, Test(body))));

        Assert.Equal(1, ranges.Created);
    }

    [Fact]
    public void NoBodyHasNoLimits() => Assert.Throws<ArgumentNullException>(() => Factory(new Counting()).Create(null!));

    private static Func<CilBuilder, CilBuilder> Constant(int value) => code => code.Op(CilOperation.LoadInt32, value);

    private static CilBuilder End(CilBuilder code) => code.Local(CilOperation.LoadLocal, 0);

    // while (local 0 >= 4) local 0 -= 4;
    private static CilBuilder Fours(CilBuilder code) => code
        .Label("four").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 4).Branch(CilOperation.BranchIfLessThanSigned, "rest")
        .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 4).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 0)
        .Branch(CilOperation.Branch, "four").Label("rest");

    private static CilBuilder Counted(
        CilBuilder code, Func<CilBuilder, CilBuilder> first, Func<CilBuilder, CilBuilder> end, CilOperation goesOn = CilOperation.BranchIfLessThanSigned)
    {
        first(code).Local(CilOperation.StoreLocal, 1).Branch(CilOperation.Branch, "test")
            .Label("start").Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1)
            .Label("test").Local(CilOperation.LoadLocal, 1);
        return end(code).Branch(goesOn, "start").Op(CilOperation.LoadInt32, 0).Return();
    }

    // The counted loop's test comes last, three instructions ahead of the constant returned.
    private static int Test(CilMethodBody body) => body.Instructions.Length - 5;

    private static IterationLimitReaderFactory Factory(Counting ranges)
    {
        var program = new LoopFixture.Program();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program), ranges, new NonFallthroughEntryFinder(), new AddressTakenVariableFinder());
    }

    private sealed class Counting : IComparedValueRangesFactory
    {
        private readonly ComparedValueRangesFactory _ranges =
            new(IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new NoCalls()), NoDeclaredValueRanges.Instance));

        public int Created { get; private set; }

        public IComparedValueRanges Create(CilMethodBody body, ValidatedControlFlowGraph graph)
        {
            Created++;
            return _ranges.Create(body, graph);
        }
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
