// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A branch on a value the code reaching it already decides goes where it would have gone: a constant jumping to a test
// jumps past it, a select falling into a join gets its own copy of the test, and a test right after a select of a
// constant tests the select's condition instead. Each rewritten body runs against the original on every combination
// of signed and unsigned edge values.
public sealed class BranchValueThreaderTests
{
    private static readonly int[] Values = [int.MinValue, -2, -1, 0, 1, 2, int.MaxValue];
    private static readonly CilOperation[] Branches =
    [
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse, CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanOrEqualSigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
    ];
    private static readonly CilOperation[] Comparisons =
    [
        CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareGreaterThanUnsigned,
        CilOperation.CompareLessThanSigned, CilOperation.CompareLessThanUnsigned,
    ];

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        var program = new IntegerCode.EmptyProgram();
        var validator = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var effects = new PureInstructionEffectReader(new ArgumentKindReader());
        Assert.Throws<ArgumentNullException>(() => new BranchValueThreader(null!, validator, dominance, effects, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new BranchValueThreader(graphs, null!, dominance, effects, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new BranchValueThreader(graphs, validator, null!, effects, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new BranchValueThreader(graphs, validator, dominance, null!, new BranchEntryCounter()));
        Assert.Throws<ArgumentNullException>(() => new BranchValueThreader(graphs, validator, dominance, effects, null!));
        Assert.Throws<ArgumentNullException>(() => Threader().Rewrite(null!));
    }

    public static TheoryData<CilOperation, int, int> BranchesAndValues()
    {
        var data = new TheoryData<CilOperation, int, int>();
        foreach (var branch in Branches)
        {
            foreach (var value in new[] { int.MinValue, -1, 0, 1, int.MaxValue })
            {
                foreach (var compared in new[] { 0, -1 })
                {
                    data.Add(branch, value, compared);
                }
            }
        }
        return data;
    }

    // if (a != 0) v = b; else v = C;  if (v <op> K) return 2; return 1;  ->  the constant's path jumps where the test
    // sends C, and the test stays for b.
    [Theory]
    [MemberData(nameof(BranchesAndValues))]
    public void AConstantJumpsWhereTheTestSendsIt(CilOperation branch, int value, int compared)
    {
        var body = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "computed")
            .Ld(value).Go(CilOperation.Branch, "join")
            .Label("computed").Arg(1)
            .Label("join").Test(branch, compared, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(body.Instructions.Length - 1, result.Instructions.Length);
        Assert.Equal(0, Count(result, CilOperation.LoadInt32, value) - Count(body, CilOperation.LoadInt32, value) + 1);
    }

    public static TheoryData<CilOperation, CilOperation, int> ComparisonsAndValues()
    {
        var data = new TheoryData<CilOperation, CilOperation, int>();
        foreach (var comparison in Comparisons)
        {
            foreach (var branch in new[] { CilOperation.BranchIfTrue, CilOperation.BranchIfFalse })
            {
                foreach (var value in new[] { int.MinValue, -1, 0, 1, 2, int.MaxValue })
                {
                    data.Add(comparison, branch, value);
                }
            }
        }
        return data;
    }

    // An inlined `bool Less(...)` leaves a comparison between the value and the branch: `(v <cmp> 1)` then brtrue.
    [Theory]
    [MemberData(nameof(ComparisonsAndValues))]
    public void AConstantRunsThroughTheComparisonsBeforeTheBranch(CilOperation comparison, CilOperation branch, int value)
    {
        var body = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "computed")
            .Ld(value).Go(CilOperation.Branch, "join")
            .Label("computed").Arg(1)
            .Label("join").Ld(1).Op(comparison).Ld(0).Op(CilOperation.CompareEqual).Go(branch, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(body.Instructions.Length - 1, result.Instructions.Length);
    }

    public static TheoryData<CilOperation, int, int, int> BranchesAndConstantPairs()
    {
        var data = new TheoryData<CilOperation, int, int, int>();
        foreach (var branch in Branches)
        {
            foreach (var (whenTrue, whenFalse) in new[] { (-1, 1), (1, 0), (0, 0), (-1, -1), (int.MinValue, int.MaxValue) })
            {
                foreach (var compared in new[] { 0, 1 })
                {
                    data.Add(branch, whenTrue, whenFalse, compared);
                }
            }
        }
        return data;
    }

    // v = a != 0 ? K1 : K2; if (v <op> K) ...  ->  no branch when both constants go the same way, else a branch on a.
    [Theory]
    [MemberData(nameof(BranchesAndConstantPairs))]
    public void ATestOfASelectOfTwoConstantsTestsItsCondition(CilOperation branch, int whenTrue, int whenFalse, int compared)
    {
        var body = new IntegerCode()
            .Ld(whenTrue).Ld(whenFalse).Arg(0).Op(CilOperation.Select)
            .Test(branch, compared, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(0, Count(result, CilOperation.Select));
        Assert.True(result.Instructions.Count(static instruction => instruction.Operand is CilOperand.BranchTarget) <= 1);
    }

    public static TheoryData<CilOperation, int, int, bool> BranchesAndConstantSides()
    {
        var data = new TheoryData<CilOperation, int, int, bool>();
        foreach (var branch in Branches)
        {
            foreach (var constant in new[] { -1, 0, 1, int.MaxValue })
            {
                foreach (var compared in new[] { 0, 1 })
                {
                    data.Add(branch, constant, compared, true);
                    data.Add(branch, constant, compared, false);
                }
            }
        }
        return data;
    }

    // v = a != 0 ? K : b + 1 (or the other way round); if (v <op> K2) ...  ->  one branch on a combined with the test of
    // b + 1, and no select. The condition takes every value, not only 0 and 1.
    [Theory]
    [MemberData(nameof(BranchesAndConstantSides))]
    public void ATestOfASelectOfOneConstantBranchesOnceWithoutTheSelect(
        CilOperation branch, int constant, int compared, bool constantWhenTrue)
    {
        var code = new IntegerCode();
        if (constantWhenTrue)
        {
            code.Ld(constant).Arg(1).Ld(1).Op(CilOperation.Add);
        }
        else
        {
            code.Arg(1).Ld(1).Op(CilOperation.Add).Ld(constant);
        }
        var body = code.Arg(0).Op(CilOperation.Select)
            .Test(branch, compared, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(0, Count(result, CilOperation.Select));
        Assert.Equal(1, result.Instructions.Count(static instruction => instruction.Operand is CilOperand.BranchTarget));
    }

    // Int32.CompareTo inlined: `if (x < y) v = -1; else v = x > y ? 1 : 0;` then `if (v < 0)`, both values reaching
    // the test through the inlined method's return (`br`), a second `br` for the caller's own return.
    [Fact]
    public void AThreeWayCompareTestedAgainstZeroThreadsThroughTheReturns()
    {
        var body = new IntegerCode()
            .Arg(0).Arg(1).Go(CilOperation.BranchIfGreaterThanOrEqualSigned, "notLess")
            .Ld(-1).Go(CilOperation.Branch, "return")
            .Label("notLess").Ld(1).Ld(0).Arg(0).Arg(1).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
            .Go(CilOperation.Branch, "return")
            .Label("return").Go(CilOperation.Branch, "callerReturn")
            .Label("callerReturn").Test(CilOperation.BranchIfGreaterThanOrEqualSigned, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(0, Count(result, CilOperation.Select));
        Assert.Equal(0, Count(result, CilOperation.LoadInt32, -1));
    }

    // A test with `br`s on the way is followed up to four; a fifth leaves it.
    [Theory]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void ATestIsFollowedThroughAFewBranches(int hops, bool threaded)
    {
        var code = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "computed")
            .Ld(5).Go(CilOperation.Branch, "hop0")
            .Label("computed").Arg(1).Go(CilOperation.Branch, "hop1");
        for (var hop = 0; hop < hops; hop++)
        {
            code.Label("hop" + hop).Go(CilOperation.Branch, "hop" + (hop + 1));
        }
        var body = code.Label("hop" + hops).Test(CilOperation.BranchIfLessThanSigned, 3, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = threaded ? AssertEquivalent(body) : Threader().Rewrite(body);

        if (!threaded)
        {
            Assert.Same(body, result);
        }
    }

    // A select falling into a join others jump to gets its own copy of the test, which the next round folds.
    [Fact]
    public void ASelectFallingIntoAJoinGetsItsOwnTest()
    {
        var body = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfFalse, "other")
            .Ld(5).Arg(1).Arg(2).Op(CilOperation.Select)
            .Label("join").Test(CilOperation.BranchIfLessThanSigned, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Label("other").Arg(1).Go(CilOperation.Branch, "join")
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(0, Count(result, CilOperation.Select));
        Assert.Equal(1, Count(result, CilOperation.BranchIfLessThanSigned));
    }

    // Every predecessor jumping a constant to a test is threaded, and a constant falling into it too.
    [Fact]
    public void EveryConstantReachingATestIsThreaded()
    {
        var body = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "first")
            .Arg(1).Go(CilOperation.BranchIfTrue, "second")
            .Ld(7).Go(CilOperation.Branch, "join")
            .Label("first").Ld(-3).Go(CilOperation.Branch, "join")
            .Label("second").Ld(0)
            .Label("join").Test(CilOperation.BranchIfLessThanSigned, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(0, Count(result, CilOperation.LoadInt32, 7));
        Assert.Equal(0, Count(result, CilOperation.LoadInt32, -3));
    }

    // Each round threads a constant into the next test; the third is the last.
    [Fact]
    public void ThreadingStopsAfterThreeRounds()
    {
        var body = new IntegerCode()
            .Ld(3).Ld(5).Ld(7).Go(CilOperation.Branch, "first")
            .Label("first").Go(CilOperation.BranchIfFalse, "firstTaken")
            .Go(CilOperation.BranchIfFalse, "secondTaken")
            .Go(CilOperation.BranchIfFalse, "thirdTaken")
            .Ld(1).Op(CilOperation.Return)
            .Label("firstTaken").Op(CilOperation.Pop).Op(CilOperation.Pop).Ld(2).Op(CilOperation.Return)
            .Label("secondTaken").Op(CilOperation.Pop).Ld(3).Op(CilOperation.Return)
            .Label("thirdTaken").Ld(4).Op(CilOperation.Return)
            .Body();

        var result = AssertEquivalent(body);

        Assert.Equal(CilOperation.Branch, result.Instructions[0].Operation);
        Assert.Equal(body.Instructions.Length - 3, result.Instructions.Length);
    }

    // A constant thread inside a try lands inside the same try.
    [Fact]
    public void AThreadInsideATryStaysInIt()
    {
        var body = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "computed")
            .Ld(-1).Go(CilOperation.Branch, "join")
            .Label("computed").Arg(1)
            .Label("join").Test(CilOperation.BranchIfGreaterThanOrEqualSigned, 0, "taken")
            .Ld(1).Store(0).Go(CilOperation.Leave, "after")
            .Label("taken").Ld(2).Store(0).Go(CilOperation.Leave, "after")
            .Label("finally").Op(CilOperation.EndFinally)
            .Label("after").Load(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], code => [new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], 1, null, null)]);

        var result = AssertEquivalent(body);

        var region = Assert.Single(result.ExceptionRegions);
        Assert.Equal(body.Instructions.Length - 1, result.Instructions.Length);
        Assert.All(result.Instructions.Take(region.TryLength).Where(static instruction => instruction.Operation == CilOperation.Branch),
            instruction => Assert.InRange(((CilOperand.BranchTarget)instruction.Operand).Offset, 0, region.TryLength - 1));
    }

    // A test whose branch falls into a try is left: a predecessor it sends past the branch would branch into the try,
    // which only falling through may enter. -1 fails `>= 0`, so threading would jump to the try's first instruction.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Filter)]
    public void ATestFallingIntoATryIsLeft(CilExceptionRegionKind kind)
    {
        var code = new IntegerCode()
            .Arg(0).Go(CilOperation.BranchIfTrue, "computed")
            .Ld(-1).Go(CilOperation.Branch, "join")
            .Label("computed").Arg(1)
            .Label("join").Test(CilOperation.BranchIfGreaterThanOrEqualSigned, 0, "after")
            .Label("try").Ld(1).Store(0).Go(CilOperation.Leave, "after");
        code = kind == CilExceptionRegionKind.Finally
            ? code.Label("handler").Op(CilOperation.EndFinally)
            : code.Label("filter").Op(CilOperation.Pop).Ld(1).Op(CilOperation.EndFilter)
                .Label("handler").Op(CilOperation.Pop).Go(CilOperation.Leave, "after");
        var filtered = kind == CilExceptionRegionKind.Filter;
        var body = code
            .Label("after").Load(0).Op(CilOperation.Return)
            .Body([CliValueKind.I4], labels =>
            [
                new(kind, labels["try"], labels[filtered ? "filter" : "handler"] - labels["try"], labels["handler"],
                    labels["after"] - labels["handler"], null, filtered ? labels["filter"] : null),
            ]);
        IntegerCode.Validate(body);

        Assert.Same(body, Threader().Rewrite(body));
    }

    // What the rule leaves: a test entered in its middle, a select entered or computed from something other than
    // numbers, a select of two computed values, too long a test or select operand, values that are not int32s, and
    // bodies without tests.
    public static TheoryData<string> Kept() =>
    [
        "no branches", "entered test", "entered select", "entered condition", "entered value", "entered operand",
        "impure condition", "impure value when false", "impure value when true", "computed values", "long operand",
        "long test", "deep test", "deep branch", "int64 values", "dead select", "loop header", "header on the way",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void ShapesTheRuleLeaveAreKept(string shape)
    {
        var body = KeptBody(shape);
        IntegerCode.Validate(body);
        Assert.Same(body, Threader().Rewrite(body));
    }

    [Fact]
    public void BodiesWithOffsetProofsAreKept()
    {
        var body = new IntegerCode()
            .Ld(1).Ld(0).Arg(0).Op(CilOperation.Select)
            .Test(CilOperation.BranchIfLessThanSigned, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body();
        Assert.NotSame(body, Threader().Rewrite(body));
        var proven = body with { ArrayBoundsProof = new([], [], [], []) };
        Assert.Same(proven, Threader().Rewrite(proven));
        var checkedBody = body with { IntegerCheckProof = new([], [], []) };
        Assert.Same(checkedBody, Threader().Rewrite(checkedBody));
    }

    private static CilMethodBody KeptBody(string shape)
    {
        var tail = static (IntegerCode code) => code
            .Test(CilOperation.BranchIfLessThanSigned, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return);
        return shape switch
        {
            "no branches" => new IntegerCode().Arg(0).Op(CilOperation.Return).Body(),
            // The test's branch is also reached from a path that loaded its own operands.
            "entered test" => new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld(5).Go(CilOperation.Branch, "join")
                .Label("other").Arg(1).Ld(0).Go(CilOperation.Branch, "compare")
                .Label("join").Ld(0)
                .Label("compare").Go(CilOperation.BranchIfLessThanSigned, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return)
                .Body(),
            "entered select" => tail(new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld(1).Ld(2).Arg(1).Go(CilOperation.Branch, "select")
                .Label("other").Ld(3).Ld(4).Arg(2)
                .Label("select").Op(CilOperation.Select)).Body(),
            "entered condition" => tail(new IntegerCode()
                .Ld(1).Ld(2).Arg(0).Go(CilOperation.BranchIfTrue, "condition")
                .Op(CilOperation.Nop)
                .Label("condition").Arg(1).Op(CilOperation.Select)).Body(),
            "entered value" => tail(new IntegerCode()
                .Ld(1).Arg(0).Go(CilOperation.BranchIfTrue, "value")
                .Op(CilOperation.Nop)
                .Label("value").Arg(1).Arg(2).Op(CilOperation.Select)).Body(),
            "entered operand" => tail(new IntegerCode()
                .Ld(1).Ld(2).Arg(0).Arg(2).Go(CilOperation.BranchIfTrue, "operand")
                .Op(CilOperation.Nop)
                .Label("operand").Arg(1).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)).Body(),
            "impure condition" => tail(new IntegerCode()
                .Ld(1).Ld(2).Arg(0).Arg(1).Op(CilOperation.Divide).Op(CilOperation.Select)).Body(),
            "impure value when false" => tail(new IntegerCode()
                .Ld(1).Arg(0).Arg(1).Op(CilOperation.Divide).Arg(2).Op(CilOperation.Select)).Body(),
            "impure value when true" => tail(new IntegerCode()
                .Arg(0).Arg(1).Op(CilOperation.Divide).Ld(1).Arg(2).Op(CilOperation.Select)).Body(),
            "computed values" => tail(new IntegerCode().Arg(1).Arg(2).Arg(0).Op(CilOperation.Select)).Body(),
            "long operand" => tail(new IntegerCode()
                .Ld(1).Ld(2).Arg(0).Ld(1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Add)
                .Ld(1).Op(CilOperation.Add).Ld(1).Op(CilOperation.Add).Op(CilOperation.Select)).Body(),
            // Ten comparisons: past what a test may take.
            "long test" => new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld(5).Go(CilOperation.Branch, "join")
                .Label("other").Arg(1)
                .Label("join").Ld(0).Op(CilOperation.CompareEqual).Ld(0).Op(CilOperation.CompareEqual)
                .Ld(0).Op(CilOperation.CompareEqual).Ld(0).Op(CilOperation.CompareEqual)
                .Ld(0).Op(CilOperation.CompareEqual).Go(CilOperation.BranchIfTrue, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return)
                .Body(),
            // A brtrue on a constant pushed over the value, and a comparison of two constants pushed over it, test
            // what the value does not decide.
            "deep test" => new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld(5).Go(CilOperation.Branch, "join")
                .Label("other").Arg(1)
                .Label("join").Ld(0).Go(CilOperation.BranchIfTrue, "taken")
                .Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Pop).Op(CilOperation.Return)
                .Body(),
            "deep branch" => new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld(5).Go(CilOperation.Branch, "join")
                .Label("other").Arg(1)
                .Label("join").Ld(0).Ld(1).Go(CilOperation.BranchIfLessThanSigned, "taken")
                .Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Pop).Op(CilOperation.Return)
                .Body(),
            "int64 values" => new IntegerCode()
                .Arg(0).Go(CilOperation.BranchIfTrue, "other")
                .Ld8(5).Go(CilOperation.Branch, "join")
                .Label("other").Ld8(6)
                .Label("join").Ld8(0).Go(CilOperation.BranchIfLessThanSigned, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return)
                .Body(),
            // `while (v) v = c;` entered with a constant and with b: sending the constant past the test, into the
            // loop's body, would give the loop a second entry.
            "loop header" => new IntegerCode()
                .Arg(1).Go(CilOperation.BranchIfTrue, "other")
                .Ld(1).Go(CilOperation.Branch, "header")
                .Label("other").Arg(0).Go(CilOperation.Branch, "header")
                .Label("body").Arg(2)
                .Label("header").Go(CilOperation.BranchIfTrue, "body")
                .Ld(1).Op(CilOperation.Return)
                .Body(),
            // The same loop, its header a `br` on the way to the test.
            "header on the way" => new IntegerCode()
                .Arg(1).Go(CilOperation.BranchIfTrue, "other")
                .Ld(1).Go(CilOperation.Branch, "join")
                .Label("other").Arg(0)
                .Label("join").Go(CilOperation.Branch, "header")
                .Label("body").Arg(2)
                .Label("header").Go(CilOperation.BranchIfTrue, "body")
                .Ld(1).Op(CilOperation.Return)
                .Body(),
            // Nothing reaches the select; only the jump reaches the test.
            _ => tail(new IntegerCode()
                .Arg(0).Go(CilOperation.Branch, "join")
                .Ld(1).Ld(2).Arg(1).Op(CilOperation.Select)
                .Label("join")).Body(),
        };
    }

    // The rewritten body is valid, and computes what the original does for every combination of edge values.
    private static CilMethodBody AssertEquivalent(CilMethodBody body)
    {
        IntegerCode.Validate(body);
        var result = Threader().Rewrite(body);
        Assert.NotSame(body, result);
        IntegerCode.Validate(result);
        foreach (var a in Values)
        {
            foreach (var b in Values)
            {
                foreach (var c in Values)
                {
                    Assert.Equal(IntegerCode.Run(body, a, b, c), IntegerCode.Run(result, a, b, c));
                }
            }
        }
        return result;
    }

    private static int Count(CilMethodBody body, CilOperation operation, int? constant = null) =>
        body.Instructions.Count(instruction => instruction.Operation == operation &&
            (constant is null || instruction.Operand is CilOperand.ConstantI4 { Value: var value } && value == constant));

    private static BranchValueThreader Threader()
    {
        var program = new IntegerCode.EmptyProgram();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter());
    }
}
