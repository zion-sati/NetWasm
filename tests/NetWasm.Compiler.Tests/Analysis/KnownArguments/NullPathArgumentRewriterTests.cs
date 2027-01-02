// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

// Each body tests argument 0 and passes it to Uses on both paths; the rows name the instructions that must load null.
public sealed class NullPathArgumentRewriterTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 1, 2, returns: false);
    private static readonly MethodInstanceModel Uses = Method("Uses", 2, 1, returns: false);
    private static readonly MethodInstanceModel Copied = Copy(Owner, new KnownArgument(0, Answers((Shape, true))));

    [Theory]
    [InlineData(CilOperation.BranchIfTrue, 2)]
    [InlineData(CilOperation.BranchIfFalse, 5)]
    public void ALoadWhereOnlyTheNullOutcomeLeadsReadsNull(CilOperation branch, int loadsNull) => Assert.Equal(
        [loadsNull], Nulls(Body(Copied, Argument(0, 0), Row(branch, 1, Target(5)),
            Argument(0, 0), Calls(CilOperation.Call, Uses, 1), Row(CilOperation.Return, 0),
            Argument(0, 0), Calls(CilOperation.Call, Uses, 1), Row(CilOperation.Return, 0))));

    // C# writes `source is ICollection<T> c` as a store to c and a branch on it, or keeps a copy with dup.
    [Fact]
    public void ACopyOfTheArgumentIsTheArgument()
    {
        Assert.Equal([4], Nulls(Body(Copied, Argument(0, 0), Local(CilOperation.StoreLocal, 1), Local(CilOperation.LoadLocal, 0),
            Row(CilOperation.BranchIfTrue, 1, Target(6)), Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))));
        Assert.Equal([4], Nulls(Body(Copied, Argument(0, 0), Row(CilOperation.Duplicate, 1), Local(CilOperation.StoreLocal, 2),
            Row(CilOperation.BranchIfTrue, 1, Target(6)), Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))));
    }

    // The null path loops back to itself and passes the argument on again in a block below it; another argument is not null
    // there, nor is this one after the paths join, or once a second test of it has been left.
    [Fact]
    public void TheWholePathCountsAndNothingAfterIt() => Assert.Equal([2, 4, 6], Nulls(Body(Copied,
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(10)),
        Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(6)),
        Argument(0, 0), Row(CilOperation.Pop, 1),
        Argument(0, 0), Row(CilOperation.Pop, 1), Argument(1, 0), Row(CilOperation.Pop, 1),
        Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0))));

    public static TheoryData<string> LeftAlone =>
    [
        "TheArgumentIsStored", "TheArgumentsAddressIsTaken", "TheLocalsAddressIsTaken", "TheLocalWasStoredInAnotherBlock",
        "ACopyOfACopy", "AnotherValueIsTested", "AnotherArgumentIsTested", "BothOutcomesLeadThere", "ABranchOfTwoOperands",
        "APathJoinsTheNullOne", "NothingLoadsItThere", "TwoValuesMeetAtTheBranch", "TheNullPathLeadsBackToTheEntry",
        "TheLocalWasLoadedInAnotherBlock",
    ];

    [Theory]
    [MemberData(nameof(LeftAlone))]
    public void ABodyThatDoesNotSayStays(string shape)
    {
        (CilOperation, CilOperand?, int)[] tail = [Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)];
        var body = shape switch
        {
            "TheArgumentIsStored" => Body(Copied, [Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(6)), Argument(1, 0),
                Row(CilOperation.StoreArgument, 1, new CilOperand.Index(0)), .. tail]),
            "TheArgumentsAddressIsTaken" => Body(Copied, [Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(6)),
                Row(CilOperation.LoadArgumentAddress, 0, new CilOperand.Index(0)), Row(CilOperation.Pop, 1), .. tail]),
            "TheLocalsAddressIsTaken" => Body(Copied, [Local(CilOperation.LoadLocalAddress, 0), Row(CilOperation.Pop, 1),
                Argument(0, 0), Local(CilOperation.StoreLocal, 1), Local(CilOperation.LoadLocal, 0),
                Row(CilOperation.BranchIfTrue, 1, Target(8)), .. tail]),
            "TheLocalWasStoredInAnotherBlock" => Body(Copied, [Argument(0, 0), Local(CilOperation.StoreLocal, 1),
                Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(4)), Local(CilOperation.LoadLocal, 0),
                Row(CilOperation.BranchIfTrue, 1, Target(8)), .. tail]),
            "ACopyOfACopy" => Body(Copied, [Argument(0, 0), Local(CilOperation.StoreLocal, 1), Local(CilOperation.LoadLocal, 0),
                Row(CilOperation.StoreLocal, 1, new CilOperand.Index(1)), Row(CilOperation.LoadLocal, 0, new CilOperand.Index(1)),
                Row(CilOperation.BranchIfTrue, 1, Target(8)), .. tail]),
            "AnotherValueIsTested" => Body(Copied, [Constant(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(4)), .. tail]),
            "AnotherArgumentIsTested" => Body(Copied, [Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(4)), .. tail]),
            "BothOutcomesLeadThere" => Body(Copied, [Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(2)), .. tail]),
            "ABranchOfTwoOperands" => Body(Copied, [Argument(0, 0), Row(CilOperation.LoadNull, 1),
                Row(CilOperation.BranchIfNotEqual, 2, Target(5)), .. tail]),
            "APathJoinsTheNullOne" => Body(Copied, [Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(4)),
                Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(6)), .. tail]),
            "NothingLoadsItThere" => Body(Copied, Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(3)), Row(CilOperation.Nop, 0),
                Row(CilOperation.Return, 0)),
            "TheLocalWasLoadedInAnotherBlock" => Body(Copied, [Argument(0, 0), Local(CilOperation.StoreLocal, 1), Local(CilOperation.LoadLocal, 0),
                Argument(1, 1), Row(CilOperation.BranchIfTrue, 2, Target(5)), Row(CilOperation.BranchIfTrue, 1, Target(8)), .. tail]),
            // `do { Uses(source); } while (source is not ICollection<T>);`: the caller enters the block too.
            "TheNullPathLeadsBackToTheEntry" => Body(Copied, Argument(0, 0), Calls(CilOperation.Call, Uses, 1), Argument(0, 0),
                Row(CilOperation.BranchIfFalse, 1, Target(0)), Row(CilOperation.Return, 0)),
            _ => Body(Copied, [Argument(1, 0), Row(CilOperation.BranchIfTrue, 1, Target(4)), Argument(0, 0),
                Row(CilOperation.Branch, 1, Target(5)), Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, Target(8)), .. tail]),
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // The path never runs for an object of a known class, which newobj made: what it calls gets null and no copy of its own.
    [Fact]
    public void AnObjectOfAKnownClassLeavesTheNullPathNullToo()
    {
        Assert.Equal([2], Nulls(NullTested(Copy(Owner, new KnownArgument(0, new KnownExactObject(Square))))));
        Assert.Equal([2], Nulls(NullTested(Copy(Owner, new KnownArgument(0, new KnownObjectOrNull(Square))))));
    }

    // A method that is no copy, and one whose argument is fixed to null, are not read.
    [Fact]
    public void OnlyACopyForAnObjectIsRead()
    {
        var plain = NullTested(Owner);
        var exact = NullTested(Copy(Owner, new KnownArgument(0, KnownNull.Instance)));
        var noInstance = plain with { MethodInstance = null };

        Assert.Same(plain, Rewriter().Rewrite(plain));
        Assert.Same(exact, Rewriter().Rewrite(exact));
        Assert.Same(noInstance, Rewriter().Rewrite(noInstance));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInputs()
    {
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var tested = new NullTestedArgumentReader();

        Assert.Throws<ArgumentNullException>(() => new NullPathArgumentRewriter(null!, new Validator(), Origins(), dominance, tested));
        Assert.Throws<ArgumentNullException>(() => new NullPathArgumentRewriter(Graphs(), null!, Origins(), dominance, tested));
        Assert.Throws<ArgumentNullException>(() => new NullPathArgumentRewriter(Graphs(), new Validator(), null!, dominance, tested));
        Assert.Throws<ArgumentNullException>(() => new NullPathArgumentRewriter(Graphs(), new Validator(), Origins(), null!, tested));
        Assert.Throws<ArgumentNullException>(() => new NullPathArgumentRewriter(Graphs(), new Validator(), Origins(), dominance, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static CilMethodBody NullTested(MethodInstanceModel method) => Body(method, Argument(0, 0),
        Row(CilOperation.BranchIfTrue, 1, Target(4)), Argument(0, 0), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0));

    private static NullPathArgumentRewriter Rewriter() =>
        new(Graphs(), new Validator(), Origins(), new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new NullTestedArgumentReader());

    // The loads the rewriter turned into ldnull; every other instruction is the body's.
    private static int[] Nulls(CilMethodBody body)
    {
        var rewritten = Rewriter().Rewrite(body);
        var changed = Enumerable.Range(0, body.Instructions.Length)
            .Where(index => !ReferenceEquals(body.Instructions[index], rewritten.Instructions[index])).ToArray();
        Assert.All(changed, index => Assert.Equal(CilOperation.LoadNull, rewritten.Instructions[index].Operation));
        return changed;
    }

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    private static (CilOperation, CilOperand?, int) Local(CilOperation operation, int height) => Row(operation, height, new CilOperand.Index(0));
}
