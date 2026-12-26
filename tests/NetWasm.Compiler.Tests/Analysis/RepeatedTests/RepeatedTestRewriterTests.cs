// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

using static RepeatedTestKit;

// `if (a < b) { ...; if (a < b) x; }`: whether the second branch goes the way the first one decided.
public sealed class RepeatedTestRewriterTests
{
    // The first test, whose branch jumps to the end.
    private const string First = "LoadLocal:0 LoadLocal:1 BranchIfGreaterThanOrEqualUnsigned";

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AnEarlierTestDecidesTheLaterOne(string shape)
    {
        var (write, expected) = Cases[shape];
        var body = Body(write);

        var rewritten = Rewriter().Rewrite(body);

        if (expected.Length == 0) Assert.Same(body, rewritten);
        else Assert.Contains(expected, Render(rewritten.Instructions), StringComparison.Ordinal);
        Stacks.Validate(Graphs.Build(rewritten));
    }

    // As far back as the rule looks, and one block further.
    [Theory]
    [InlineData(RepeatedTestRewriter.MaximumDistance - 1, true)]
    [InlineData(RepeatedTestRewriter.MaximumDistance, false)]
    public void ATestIsLookedForAFewBlocksBack(int between, bool decided)
    {
        var body = Body(code =>
        {
            Test(code, "end");
            // Blocks that end in tests of other values.
            for (var block = 0; block < between; block++)
            {
                code.Get(0).Op(CilOperation.LoadInt32, 100 + block).Branch(CilOperation.BranchIfEqual, "end");
            }
            return Test(code, "end").Label("end").Return();
        });

        Assert.Equal(decided, !ReferenceEquals(body, Rewriter().Rewrite(body)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var (tests, implication) = (new BlockTestReader(new BranchOrderReader()), new TestImplication());
        var (written, taken) = (new WrittenSlotFinder(), new AddressTakenVariableFinder());

        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(null!, Stacks, tests, implication, written, taken));
        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(Graphs, null!, tests, implication, written, taken));
        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(Graphs, Stacks, null!, implication, written, taken));
        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(Graphs, Stacks, tests, null!, written, taken));
        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(Graphs, Stacks, tests, implication, null!, taken));
        Assert.Throws<ArgumentNullException>(() => new RepeatedTestRewriter(Graphs, Stacks, tests, implication, written, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static RepeatedTestRewriter Rewriter() => new(Graphs, Stacks, new BlockTestReader(new BranchOrderReader()), new TestImplication(),
        new WrittenSlotFinder(), new AddressTakenVariableFinder());

    // if (local 0 >= local 1) goto target, as numbers without a sign.
    private static CilBuilder Test(CilBuilder code, string target, CilOperation branch = CilOperation.BranchIfGreaterThanOrEqualUnsigned) =>
        code.Get(0).Get(1).Branch(branch, target);

    // An effect to tell the paths by.
    private static CilBuilder Mark(CilBuilder code, int value) => code.Op(CilOperation.LoadInt32, value).Op(CilOperation.Pop);

    private static readonly Dictionary<string, (Func<CilBuilder, CilBuilder> Write, string Expected)> Cases = new()
    {
        ["the same test past the first falls through"] =
            (static code => Mark(Test(Test(code, "end"), "end"), 1).Label("end").Return(), $"{First}>5 LoadInt32:1"),
        ["the opposite test past the first jumps"] = (static code => Mark(Test(Test(code, "end"), "end", CilOperation.BranchIfLessThanUnsigned), 1)
            .Label("end").Return(), $"{First}>6 Branch>6 LoadInt32:1"),
        ["the same test where the first jumped to"] = (static code => Mark(Mark(Test(Test(code, "taken").Return().Label("taken"), "end"), 1)
            .Return().Label("end"), 2).Return(), $"{First}>4 Return Branch>8 LoadInt32:1"),
        ["a test between that says nothing"] = (static code => Mark(Test(Test(code, "end").Argument(0)
            .Branch(CilOperation.BranchIfTrue, "end"), "end"), 1).Label("end").Return(), "LoadArgument:0 BranchIfTrue>7 LoadInt32:1"),
        ["nops among the loads"] = (static code => Mark(Test(code, "end").Get(0).Op(CilOperation.Nop).Get(1).Op(CilOperation.Nop)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "end"), 1).Label("end").Return(), $"{First}>5 LoadInt32:1"),
        ["one value tested twice"] = (static code => Mark(code.Argument(1).Branch(CilOperation.BranchIfFalse, "end").Argument(1)
            .Branch(CilOperation.BranchIfFalse, "end"), 1).Label("end").Return(), "LoadArgument:1 BranchIfFalse>4 LoadInt32:1"),
        ["another value stored between"] = (static code => Mark(Test(Test(code, "end").Op(CilOperation.LoadInt64, 3).Set(2), "end"), 1)
            .Label("end").Return(), "StoreLocal:2 LoadInt32:1"),
        ["a value stored between"] = (static code => Mark(Test(Test(code, "end").Op(CilOperation.LoadInt32, 3).Set(0), "end"), 1).Label("end")
            .Return(), ""),
        ["a value stored in a block between"] = (static code => Mark(Test(Test(code, "end").Op(CilOperation.LoadInt32, 3).Set(1).Argument(0)
            .Branch(CilOperation.BranchIfTrue, "end"), "end"), 1).Label("end").Return(), ""),
        ["an equality the first test rules out"] = (static code => Mark(Test(Test(code, "end"), "end", CilOperation.BranchIfEqual), 1).Label("end")
            .Return(), $"{First}>5 LoadInt32:1"),
        ["signs that differ"] = (static code => Mark(Test(Test(code, "end"), "end", CilOperation.BranchIfLessThanSigned), 1).Label("end")
            .Return(), ""),
        ["the values the other way around"] = (static code => Mark(Test(code, "end").Get(1).Get(0)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "end"), 1).Label("end").Return(), ""),
        ["a value whose address is taken"] = (static code => Mark(Test(Test(code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop),
            "end"), "end"), 1).Label("end").Return(), ""),
        ["a second way in"] = (static code => Mark(Test(Test(code.Argument(0).Branch(CilOperation.BranchIfTrue, "second"), "end").Label("second"),
            "end"), 1).Label("end").Return(), ""),
        ["a test that goes one place either way"] =
            (static code => Mark(Test(Test(code, "next").Label("next"), "end"), 1).Label("end").Return(), ""),
        ["one test"] = (static code => Mark(Test(code, "end"), 1).Label("end").Return(), ""),
    };
}
