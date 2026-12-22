// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ThreeWayTests;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A test of a three-way comparison of two values, held in a local or read straight off the stack, tests the two values:
// every chain of constants, comparisons and selects, tested by every branch, comparison and select against constants on
// either side of its values, runs as the original does on every pair of signed and unsigned edge values. Locals the
// fold cannot prove still hold the chain at the test are left alone.
public sealed class ThreeWayCompareTestFolderTests
{
    private static readonly int[] Values = [int.MinValue, -2, -1, 0, 1, 2, int.MaxValue];
    private static readonly ImmutableArray<CliValueKind> Locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4];
    private static readonly CilOperation[] Tests =
    [
        CilOperation.Select,
        CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned, CilOperation.CompareLessThanSigned,
        CilOperation.CompareGreaterThanUnsigned, CilOperation.CompareLessThanUnsigned,
        CilOperation.BranchIfTrue, CilOperation.BranchIfFalse,
        CilOperation.BranchIfEqual, CilOperation.BranchIfNotEqual,
        CilOperation.BranchIfGreaterThanSigned, CilOperation.BranchIfGreaterThanOrEqualSigned,
        CilOperation.BranchIfLessThanSigned, CilOperation.BranchIfLessThanOrEqualSigned,
        CilOperation.BranchIfGreaterThanUnsigned, CilOperation.BranchIfGreaterThanOrEqualUnsigned,
        CilOperation.BranchIfLessThanUnsigned, CilOperation.BranchIfLessThanOrEqualUnsigned,
    ];

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var program = new IntegerCode.EmptyProgram();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        IThreeWayComparisonReader[] readers = [new SelectChainComparisonReader()];
        var tests = new ThreeWayTestReader();
        var decider = new ThreeWayTestDecider(new IntegerComparisonOperationDecider());
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(null!, stacks, dominance, readers, tests, decider));
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(graphs, null!, dominance, readers, tests, decider));
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(graphs, stacks, null!, readers, tests, decider));
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(graphs, stacks, dominance, null!, tests, decider));
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(graphs, stacks, dominance, readers, null!, decider));
        Assert.Throws<ArgumentNullException>(() => new ThreeWayCompareTestFolder(graphs, stacks, dominance, readers, tests, null!));
        Assert.Throws<ArgumentNullException>(() => Folder().Rewrite(null!));
        Assert.Throws<ArgumentNullException>(() => new SelectChainComparisonReader().Read([], null!).ToList());
    }

    // SpanHelpers.BinarySearch with Int32.CompareTo inlined: `c == 0` then `c > 0` become `x != y` then `x <= y`.
    [Fact]
    public void BinarySearchesTestTheirValuesInsteadOfTheirComparison()
    {
        var body = new IntegerCode()
            .Arg(0).Store(1).Arg(1).Store(2)
            .Ld(-1).Ld(1).Ld(0).Load(1).Load(2).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
            .Load(1).Load(2).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0)
            .Load(0).Go(CilOperation.BranchIfTrue, "unequal")
            .Ld(0).Op(CilOperation.Return)
            .Label("unequal").Load(0).Ld(0).Go(CilOperation.BranchIfLessThanOrEqualSigned, "less")
            .Ld(1).Op(CilOperation.Return)
            .Label("less").Ld(-1).Op(CilOperation.Return)
            .Body(Locals);

        var result = AssertEquivalent(body);

        Assert.Equal(body.MaxStack + 1, result.MaxStack);
        var store = result.Instructions.ToList().FindIndex(static instruction =>
            instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: 0 } });
        Assert.Equal(
            [
                (CilOperation.LoadLocal, 1), (CilOperation.LoadLocal, 2), (CilOperation.BranchIfNotEqual, -1),
                (CilOperation.LoadInt32, 0), (CilOperation.Return, -1),
                (CilOperation.LoadLocal, 1), (CilOperation.LoadLocal, 2), (CilOperation.BranchIfLessThanOrEqualSigned, -1),
            ],
            result.Instructions.Skip(store + 1).Take(8).Select(static instruction => (instruction.Operation,
                instruction.Operand is CilOperand.Index { Value: var index } ? index :
                instruction.Operand is CilOperand.ConstantI4 { Value: var value } ? value : -1)));
    }

    // Every chain, read from a local or straight off the stack, tested by every branch, comparison and select.
    [Theory]
    [InlineData("signed")]
    [InlineData("swapped")]
    [InlineData("unsigned")]
    [InlineData("equal first")]
    [InlineData("equality")]
    [InlineData("nested")]
    public void EveryTestOfEveryChainTestsAsTheChainDoes(string chain)
    {
        foreach (var (held, locals) in new[] { (true, false), (true, true), (false, false), (false, true) })
        {
            foreach (var test in Tests)
            {
                foreach (var against in test is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse or CilOperation.Select
                    ? [0] : new[] { -2, -1, 0, 1, 2 })
                {
                    var code = new IntegerCode();
                    if (locals)
                    {
                        code.Arg(0).Store(1).Arg(1).Store(2);
                    }
                    var x = locals ? static code => code.Load(1) : (Func<IntegerCode, IntegerCode>)(static code => code.Arg(0));
                    var y = locals ? static code => code.Load(2) : (Func<IntegerCode, IntegerCode>)(static code => code.Arg(1));
                    if (held)
                    {
                        Chain(code, chain, x, y).Store(0);
                    }
                    if (test == CilOperation.Select)
                    {
                        code.Ld(2).Ld(1);
                    }
                    if (held)
                    {
                        code.Load(0);
                    }
                    else
                    {
                        Chain(code, chain, x, y);
                    }
                    if (test is CilOperation.Select)
                    {
                        code.Op(CilOperation.Select).Op(CilOperation.Return);
                    }
                    else if (test.ToString().StartsWith("Compare", StringComparison.Ordinal))
                    {
                        code.Ld(against).Op(test).Op(CilOperation.Return);
                    }
                    else
                    {
                        code.Test(test, against, "taken")
                            .Ld(1).Op(CilOperation.Return)
                            .Label("taken").Ld(2).Op(CilOperation.Return);
                    }
                    var body = code.Body(Locals);

                    var result = AssertEquivalent(body, $"{(held ? "held" : "direct")} {(locals ? "locals" : "arguments")} {test} {against}");

                    Assert.DoesNotContain(result.Instructions, static instruction =>
                        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } });
                    Assert.Equal((held ? Chain(new IntegerCode(), chain, x, y).Body().Instructions.Count(static instruction =>
                            instruction.Operation == CilOperation.Select) : 0) + (test == CilOperation.Select ? 1 : 0),
                        result.Instructions.Count(static instruction => instruction.Operation == CilOperation.Select));
                }
            }
        }
    }

    // A value stored only in the entry block, or ahead of the chain in its block, is the one the chain compared wherever
    // the chain's store reaches: an argument narrowed at entry, a local set up there, one stored twice ahead of the chain,
    // a local never stored, and an entry block a loop enters again, whose store the chain follows on every pass.
    [Theory]
    [InlineData("argument stored at entry")]
    [InlineData("local stored at entry")]
    [InlineData("stored twice ahead")]
    [InlineData("never stored")]
    [InlineData("entry entered again")]
    public void ValuesEveryPathSetsBeforeTheChainAreTheValuesAtTheTest(string shape)
    {
        static IntegerCode X(IntegerCode code) => code.Arg(0);
        static IntegerCode Y(IntegerCode code) => code.Arg(1);
        static IntegerCode Local(IntegerCode code) => code.Load(1);
        var code = new IntegerCode();
        switch (shape)
        {
            case "argument stored at entry":
                code.Arg(0).Ld(255).Op(CilOperation.BitwiseAnd).Op(CilOperation.StoreArgument, 0)
                    .Arg(2).Go(CilOperation.BranchIfTrue, "next").Label("next");
                Chain(code, "signed", X, Y).Store(0);
                break;
            case "local stored at entry":
                code.Arg(0).Store(1).Arg(2).Go(CilOperation.BranchIfTrue, "next").Label("next");
                Chain(code, "signed", Local, Y).Store(0);
                break;
            case "stored twice ahead":
                code.Arg(2).Store(1).Arg(0).Store(1);
                Chain(code, "signed", Local, Y).Store(0);
                break;
            case "never stored":
                Chain(code, "signed", Local, Y).Store(0);
                break;
            default:
                code.Label("top").Arg(0).Ld(1).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 0)
                    .Load(2).Go(CilOperation.BranchIfTrue, "next").Label("next");
                Chain(code, "signed", X, Y).Store(0)
                    .Load(0).Go(CilOperation.BranchIfTrue, "taken")
                    .Load(2).Go(CilOperation.BranchIfTrue, "last")
                    .Ld(1).Store(2).Go(CilOperation.Branch, "top")
                    .Label("last").Ld(3).Op(CilOperation.Return)
                    .Label("taken").Load(2).Go(CilOperation.BranchIfTrue, "second")
                    .Ld(1).Store(2).Go(CilOperation.Branch, "top")
                    .Label("second").Ld(4).Op(CilOperation.Return);
                break;
        }
        if (shape != "entry entered again")
        {
            code.Load(0).Test(CilOperation.BranchIfLessThanOrEqualSigned, 0, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return);
        }

        var result = AssertEquivalent(code.Body(Locals), shape);

        Assert.DoesNotContain(result.Instructions, static instruction =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } });
    }

    // The values change on every pass of a loop, and the chain is computed again from them before each test.
    [Fact]
    public void TestsInALoopReadTheValuesOfTheirPass()
    {
        var body = new IntegerCode()
            .Ld(0).Store(2).Ld(0).Store(3)
            .Label("head").Load(2).Arg(0).Op(CilOperation.Add).Store(1)
            .Ld(-1).Ld(1).Ld(0).Load(1).Arg(1).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
            .Load(1).Arg(1).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0)
            .Load(0).Go(CilOperation.BranchIfFalse, "equal")
            .Load(0).Ld(0).Go(CilOperation.BranchIfGreaterThanSigned, "greater")
            .Load(3).Ld(1).Op(CilOperation.Add).Store(3).Go(CilOperation.Branch, "next")
            .Label("greater").Load(3).Ld(3).Op(CilOperation.Add).Store(3).Go(CilOperation.Branch, "next")
            .Label("equal").Load(3).Ld(7).Op(CilOperation.Add).Store(3)
            .Label("next").Load(2).Ld(1).Op(CilOperation.Add).Store(2)
            .Load(2).Ld(3).Go(CilOperation.BranchIfLessThanSigned, "head")
            .Load(3).Op(CilOperation.Return)
            .Body([CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4]);

        var result = AssertEquivalent(body);

        Assert.Equal(2, result.Instructions.Count(static instruction => instruction.Operation == CilOperation.Select));
        Assert.DoesNotContain(result.Instructions, static instruction =>
            instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: 0 } });
    }

    [Theory]
    [InlineData("no select")]
    [InlineData("stored twice")]
    [InlineData("address taken")]
    [InlineData("constant")]
    [InlineData("comparison")]
    [InlineData("condition not compared")]
    [InlineData("false arm not a chain")]
    [InlineData("true arm not a chain")]
    [InlineData("too long")]
    [InlineData("entered")]
    [InlineData("same value")]
    [InlineData("other values")]
    [InlineData("unreachable")]
    [InlineData("unreachable test")]
    [InlineData("mixed kinds")]
    [InlineData("floats")]
    [InlineData("mixed signs")]
    [InlineData("argument stored")]
    [InlineData("argument stored in another block")]
    [InlineData("argument address taken")]
    [InlineData("value stored after")]
    [InlineData("value stored twice")]
    [InlineData("value stored in another block")]
    [InlineData("store does not reach")]
    [InlineData("read before the store")]
    [InlineData("stored at a join")]
    [InlineData("tested at a join")]
    [InlineData("returned")]
    [InlineData("added")]
    [InlineData("joined before constant")]
    [InlineData("joined before branch")]
    [InlineData("region")]
    public void TestsTheChainMayNotReachAreKept(string shape)
    {
        var body = KeptBody(shape);
        IntegerCode.Validate(body);

        Assert.Same(body, Folder().Rewrite(body));
    }

    [Fact]
    public void BodiesWithOffsetProofsAreKept()
    {
        var body = Chain(new IntegerCode(), "signed", static code => code.Arg(0), static code => code.Arg(1))
            .Store(0).Load(0).Test(CilOperation.BranchIfTrue, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return)
            .Body(Locals);
        Assert.NotSame(body, Folder().Rewrite(body));
        var proven = body with { ArrayBoundsProof = new([], [], [], []) };
        Assert.Same(proven, Folder().Rewrite(proven));
        var checkedBody = body with { IntegerCheckProof = new([], [], []) };
        Assert.Same(checkedBody, Folder().Rewrite(checkedBody));
    }

    // A sign-only chain, as a difference is, holds some value of each ordering's sign, so a test against zero reads an
    // ordering from it and a test against any other constant does not.
    [Fact]
    public void ASignOnlyChainIsReadOnlyAgainstZero()
    {
        static CilMethodBody Body(int against) =>
            Chain(new IntegerCode(), "signed", static code => code.Arg(0), static code => code.Arg(1))
                .Test(CilOperation.BranchIfEqual, against, "taken")
                .Ld(1).Op(CilOperation.Return)
                .Label("taken").Ld(2).Op(CilOperation.Return)
                .Body(Locals);
        var program = new IntegerCode.EmptyProgram();
        var folder = new ThreeWayCompareTestFolder(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            [new SignOnlyReader(new SelectChainComparisonReader())], new ThreeWayTestReader(),
            new ThreeWayTestDecider(new IntegerComparisonOperationDecider()));
        var againstOne = Body(1);
        var againstZero = Body(0);

        Assert.Same(againstOne, folder.Rewrite(againstOne));
        Assert.NotSame(againstZero, folder.Rewrite(againstZero));
        Assert.NotSame(againstOne, Folder().Rewrite(againstOne));
    }

    private static CilMethodBody KeptBody(string shape)
    {
        static IntegerCode X(IntegerCode code) => code.Arg(0);
        static IntegerCode Y(IntegerCode code) => code.Arg(1);
        static IntegerCode Signed(IntegerCode code) => Chain(code, "signed", X, Y);
        static IntegerCode Test(IntegerCode code) => code
            .Load(0).Test(CilOperation.BranchIfTrue, 0, "taken")
            .Ld(1).Op(CilOperation.Return)
            .Label("taken").Ld(2).Op(CilOperation.Return);
        var code = new IntegerCode();
        var locals = Locals;
        switch (shape)
        {
            case "no select":
                Test(code.Arg(0).Arg(1).Op(CilOperation.CompareGreaterThanSigned).Store(0));
                break;
            case "stored twice":
                Test(Signed(code.Ld(3).Store(0)).Store(0));
                break;
            case "address taken":
                Test(Signed(code.Op(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)).Store(0));
                break;
            case "constant":
                Test(code.Ld(1).Ld(0).Arg(2).Op(CilOperation.Select).Op(CilOperation.Pop).Ld(3).Store(0));
                break;
            case "comparison":
                Test(code.Ld(1).Ld(0).Arg(2).Op(CilOperation.Select).Op(CilOperation.Pop)
                    .Arg(0).Arg(1).Op(CilOperation.CompareLessThanUnsigned).Store(0));
                break;
            case "condition not compared":
                Test(code.Ld(-1).Ld(0).Arg(2).Op(CilOperation.Select).Store(0));
                break;
            case "false arm not a chain":
                Test(code.Ld(-1).Arg(2).Arg(0).Arg(1).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0));
                break;
            case "true arm not a chain":
                Test(code.Arg(2).Ld(0).Arg(0).Arg(1).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0));
                break;
            case "too long":
                code.Ld(-1).Ld(1).Ld(2).Ld(3).Ld(0);
                foreach (var comparison in new[]
                {
                    CilOperation.CompareEqual, CilOperation.CompareEqual, CilOperation.CompareGreaterThanSigned,
                    CilOperation.CompareLessThanSigned,
                })
                {
                    code.Arg(0).Arg(1).Op(comparison).Op(CilOperation.Select);
                }
                Test(code.Store(0));
                break;
            case "entered":
                code.Ld(-1).Ld(1).Ld(0).Arg(0).Arg(1).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
                    .Label("inside").Arg(0).Arg(1).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0)
                    .Load(0).Go(CilOperation.BranchIfTrue, "taken")
                    .Ld(-1).Ld(9).Go(CilOperation.Branch, "inside")
                    .Label("taken").Ld(2).Op(CilOperation.Return);
                break;
            case "same value":
                Test(Chain(code, "signed", X, X).Store(0));
                break;
            case "other values":
                Test(code.Ld(-1).Ld(1).Ld(0).Arg(0).Arg(1).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select)
                    .Arg(0).Arg(2).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0));
                break;
            case "unreachable":
                Test(Signed(code.Ld(1).Op(CilOperation.Return)).Store(0));
                break;
            case "unreachable test":
                Test(Signed(code).Store(0).Ld(1).Op(CilOperation.Return));
                break;
            case "mixed kinds":
                locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.NativeInt];
                code.Arg(0).Store(1).Arg(1).Op(CilOperation.ConvertNativeInt).Store(2);
                Test(Chain(code, "signed", static code => code.Load(1), static code => code.Load(2)).Store(0));
                break;
            case "floats":
                locals = [CliValueKind.I4, CliValueKind.F8, CliValueKind.F8];
                code.Arg(0).Op(CilOperation.ConvertFloat64).Store(1).Arg(1).Op(CilOperation.ConvertFloat64).Store(2);
                Test(Chain(code, "signed", static code => code.Load(1), static code => code.Load(2)).Store(0));
                break;
            case "mixed signs":
                Test(code.Ld(-1).Ld(1).Ld(0).Arg(0).Arg(1).Op(CilOperation.CompareGreaterThanUnsigned).Op(CilOperation.Select)
                    .Arg(0).Arg(1).Op(CilOperation.CompareLessThanSigned).Op(CilOperation.Select).Store(0));
                break;
            case "argument stored":
                Test(Signed(code).Store(0).Arg(0).Ld(1).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 0));
                break;
            case "argument stored in another block":
                code.Arg(2).Go(CilOperation.BranchIfTrue, "next")
                    .Arg(0).Ld(1).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 0).Label("next");
                Test(Signed(code).Store(0));
                break;
            case "argument address taken":
                Test(Signed(code.Op(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)).Store(0));
                break;
            case "value stored after":
                Test(Chain(code, "signed", static code => code.Load(1), Y).Store(0).Arg(0).Store(1));
                break;
            case "value stored twice":
                code.Arg(0).Store(1).Arg(2).Go(CilOperation.BranchIfTrue, "next").Arg(2).Store(1).Label("next");
                Test(Chain(code, "signed", static code => code.Load(1), Y).Store(0));
                break;
            case "value stored in another block":
                code.Arg(2).Go(CilOperation.BranchIfTrue, "first").Label("first")
                    .Arg(0).Store(1).Arg(2).Go(CilOperation.BranchIfTrue, "next").Label("next");
                Test(Chain(code, "signed", static code => code.Load(1), Y).Store(0));
                break;
            case "store does not reach":
                Test(Signed(code.Arg(2).Go(CilOperation.BranchIfTrue, "skip")).Store(0).Label("skip"));
                break;
            case "read before the store":
                Signed(code.Load(0).Ld(0).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.Pop)).Store(0)
                    .Ld(1).Op(CilOperation.Return);
                break;
            case "stored at a join":
                Test(Signed(code.Ld(5).Arg(2).Go(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop))
                    .Label("join").Store(0));
                break;
            case "tested at a join":
                Signed(code.Ld(5).Arg(2).Go(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop))
                    .Label("join").Go(CilOperation.BranchIfTrue, "taken")
                    .Ld(1).Op(CilOperation.Return)
                    .Label("taken").Ld(2).Op(CilOperation.Return);
                break;
            case "returned":
                Signed(code).Store(0).Load(0).Op(CilOperation.Return);
                break;
            case "added":
                Signed(code).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Op(CilOperation.Return);
                break;
            case "joined before constant":
                Signed(code).Store(0)
                    .Ld(5).Arg(2).Go(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop).Load(0)
                    .Label("join").Ld(0).Go(CilOperation.BranchIfGreaterThanSigned, "taken")
                    .Ld(1).Op(CilOperation.Return)
                    .Label("taken").Ld(2).Op(CilOperation.Return);
                break;
            case "joined before branch":
                Signed(code).Store(0)
                    .Ld(5).Ld(0).Arg(2).Go(CilOperation.BranchIfTrue, "join").Op(CilOperation.Pop).Op(CilOperation.Pop)
                    .Load(0).Ld(0)
                    .Label("join").Go(CilOperation.BranchIfGreaterThanSigned, "taken")
                    .Ld(1).Op(CilOperation.Return)
                    .Label("taken").Ld(2).Op(CilOperation.Return);
                break;
            default:
                Signed(code).Store(0).Go(CilOperation.Leave, "after")
                    .Label("finally").Op(CilOperation.EndFinally)
                    .Label("after");
                return Test(code).Body(locals, code =>
                    [new(CilExceptionRegionKind.Finally, 0, code["finally"], code["finally"], 1, null, null)]);
        }
        return code.Body(locals);
    }

    // The chains: CompareTo, its comparisons written the other way round or unsigned, equality tested first, equality
    // alone, and selects nested to the chain's instruction limit.
    private static IntegerCode Chain(IntegerCode code, string chain, Func<IntegerCode, IntegerCode> x, Func<IntegerCode, IntegerCode> y)
    {
        IntegerCode Compare(Func<IntegerCode, IntegerCode> first, Func<IntegerCode, IntegerCode> second, CilOperation comparison) =>
            second(first(code)).Op(comparison);
        switch (chain)
        {
            case "signed":
                code.Ld(-1).Ld(1).Ld(0);
                Compare(x, y, CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select);
                return Compare(x, y, CilOperation.CompareLessThanSigned).Op(CilOperation.Select);
            case "swapped":
                code.Ld(-1).Ld(1).Ld(0);
                Compare(y, x, CilOperation.CompareLessThanSigned).Op(CilOperation.Select);
                return Compare(x, y, CilOperation.CompareLessThanSigned).Op(CilOperation.Select);
            case "unsigned":
                code.Ld(-1).Ld(1).Ld(0);
                Compare(x, y, CilOperation.CompareGreaterThanUnsigned).Op(CilOperation.Select);
                return Compare(y, x, CilOperation.CompareGreaterThanUnsigned).Op(CilOperation.Select);
            case "equal first":
                code.Ld(0).Ld(-1).Ld(1);
                Compare(x, y, CilOperation.CompareLessThanSigned).Op(CilOperation.Select);
                return Compare(x, y, CilOperation.CompareEqual).Op(CilOperation.Select);
            case "equality":
                code.Ld(5).Ld(7);
                return Compare(x, y, CilOperation.CompareEqual).Op(CilOperation.Select);
            default:
                Assert.Equal(16, SelectChainComparisonReader.ChainInstructionLimit);
                code.Ld(-1).Ld(1).Ld(2).Ld(0);
                Compare(x, y, CilOperation.CompareEqual).Op(CilOperation.Select);
                Compare(x, y, CilOperation.CompareGreaterThanSigned).Op(CilOperation.Select);
                return Compare(x, y, CilOperation.CompareLessThanSigned).Op(CilOperation.Select);
        }
    }

    // The rewritten body is valid, and computes what the original does for every pair of edge values.
    private static CilMethodBody AssertEquivalent(CilMethodBody body, string? context = null)
    {
        IntegerCode.Validate(body);
        var result = Folder().Rewrite(body);
        Assert.True(!ReferenceEquals(body, result), context);
        IntegerCode.Validate(result);
        foreach (var a in Values)
        {
            foreach (var b in Values)
            {
                Assert.True(IntegerCode.Run(body, a, b, 0) == IntegerCode.Run(result, a, b, 0), $"{context} ({a}, {b})");
            }
        }
        return result;
    }

    // The chains another reader finds, marked sign-only.
    private sealed class SignOnlyReader(IThreeWayComparisonReader chains) : IThreeWayComparisonReader
    {
        public IEnumerable<KeyValuePair<int, ThreeWayComparison>> Read(
            ImmutableArray<CilInstruction> instructions,
            Func<ValidatedControlFlowGraph> validated) =>
            chains.Read(instructions, validated).Select(static pair => KeyValuePair.Create(pair.Key, pair.Value with { SignOnly = true }));
    }

    private static ThreeWayCompareTestFolder Folder()
    {
        var program = new IntegerCode.EmptyProgram();
        return new(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()),
            [new SelectChainComparisonReader()], new ThreeWayTestReader(),
            new ThreeWayTestDecider(new IntegerComparisonOperationDecider()));
    }
}
