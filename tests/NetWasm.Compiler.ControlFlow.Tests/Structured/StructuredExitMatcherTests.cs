// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredContractFixtures;
using New = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// The exit matcher over fakes of what it asks: the instruction at an offset, whether an instruction is the source one
// and whether it branches where the exit says.
public sealed class StructuredExitMatcherTests
{
    private static readonly New.StructuredBlockId Target = new(0);

    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var fakes = new Fakes(I(0, CilOperation.Nop));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredExitMatcher(null!, fakes, fakes));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredExitMatcher(fakes, null!, fakes));
        Assert.Throws<ArgumentNullException>(() => new New.StructuredExitMatcher(fakes, fakes, null!));
    }

    [Fact]
    public void AFallthroughIsNoInstructionAndAsksNothing()
    {
        var fakes = new Fakes(I(0, CilOperation.Nop));

        Assert.Null(Matcher(fakes).Match(new New.StructuredFallthroughExit(null), Method(), Index(I(0, CilOperation.Nop))));
        Assert.Empty(fakes.Calls);
    }

    [Theory]
    [InlineData(CilOperation.Branch, false)]
    [InlineData(CilOperation.Leave, true)]
    public void ABranchOrLeaveIsTheSourceInstructionOfItsOperationWhoseTargetMatches(CilOperation operation, bool leave)
    {
        var source = I(6, operation, new CilOperand.BranchTarget(0));
        var fakes = new Fakes(source);
        var method = Method();
        var index = Index(source);
        New.StructuredBlockExit exit = leave ? new New.StructuredLeaveExit(6, Target) : new New.StructuredBranchExit(6, Target);

        var matched = Matcher(fakes).Match(exit, method, index);

        Assert.Same(source, matched);
        Assert.Equal(["find 6", "target"], fakes.Calls);
        Assert.Equal((source, Target, method), fakes.Targeted.Single());
        Assert.Same(index, fakes.FoundIn.Single());
    }

    [Theory]
    [InlineData(CilOperation.Leave, false)]
    [InlineData(CilOperation.Branch, true)]
    [InlineData(CilOperation.Nop, false)]
    [InlineData(CilOperation.Nop, true)]
    public void ABranchOrLeaveOverAnotherOperationIsRejectedBeforeItsTarget(CilOperation operation, bool leave)
    {
        var fakes = new Fakes(I(6, operation));
        New.StructuredBlockExit exit = leave ? new New.StructuredLeaveExit(6, Target) : new New.StructuredBranchExit(6, Target);

        var failure = Assert.Throws<InvalidOperationException>(() => Matcher(fakes).Match(exit, Method(), Index(I(6, operation))));

        Assert.Equal("A structured branch does not match its source operation.", failure.Message);
        Assert.Empty(fakes.Targeted);
    }

    [Fact]
    public void AConditionIsTheSourceInstructionOfItsOperationWhoseTakenTargetMatches()
    {
        var source = I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0));
        var fakes = new Fakes(source);
        var method = Method();
        var taken = new New.StructuredBlockId(0);

        var matched = Matcher(fakes).Match(Condition(2, CilOperation.BranchIfTrue, taken, new(7)), method, Index(source));

        Assert.Same(source, matched);
        Assert.Equal(["find 2", "target"], fakes.Calls);
        Assert.Equal((source, taken, method), fakes.Targeted.Single());
    }

    [Fact]
    public void AConditionOverAnotherOperationIsRejectedBeforeItsTarget()
    {
        var fakes = new Fakes(I(2, CilOperation.BranchIfFalse));

        var failure = Assert.Throws<InvalidOperationException>(() => Matcher(fakes).Match(
            Condition(2, CilOperation.BranchIfTrue, Target, Target), Method(), Index(I(2, CilOperation.BranchIfFalse))));

        Assert.Equal("A structured condition does not match its source operation.", failure.Message);
        Assert.Empty(fakes.Targeted);
    }

    [Fact]
    public void ATerminalIsItsOwnInstructionOnceItIsTheSourceOne()
    {
        var terminal = I(8, CilOperation.Throw);
        var fakes = new Fakes(terminal);
        var index = Index(terminal);

        var matched = Matcher(fakes).Match(new New.StructuredTerminalExit(terminal), Method(), index);

        Assert.Same(terminal, matched);
        Assert.Equal(["match 8"], fakes.Calls);
        Assert.Same(index, fakes.MatchedIn.Single());
    }

    [Fact]
    public void AnExitOfAnotherKindIsRejectedByItsTypeName()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            Matcher(new Fakes(I(0, CilOperation.Nop))).Match(new UnsupportedExit(), Method(), Index(I(0, CilOperation.Nop))));

        Assert.Equal($"Unsupported structured block exit {typeof(UnsupportedExit).FullName}.", failure.Message);
    }

    [Fact]
    public void AFailureOfTheTargetCheckEndsTheMatch()
    {
        var source = I(6, CilOperation.Branch, new CilOperand.BranchTarget(0));
        var fakes = new Fakes(source) { TargetFails = true };

        Assert.Throws<NotSupportedException>(() =>
            Matcher(fakes).Match(new New.StructuredBranchExit(6, Target), Method(), Index(source)));
    }

    private static New.StructuredExitMatcher Matcher(Fakes fakes) => new(fakes, fakes, fakes);

    private static New.StructuredConditionalExit Condition(
        int offset, CilOperation operation, New.StructuredBlockId taken, New.StructuredBlockId notTaken) =>
        new(new New.StructuredCondition(offset, operation, 0, CliValueKind.I4, null), taken, notTaken);

    private sealed record UnsupportedExit : New.StructuredBlockExit;

    private sealed class Fakes(CilInstruction source) :
        New.IStructuredSourceInstructionFinder, New.IStructuredSourceInstructionMatcher, New.IStructuredBranchTargetMatcher
    {
        public bool TargetFails { get; init; }

        public List<string> Calls { get; } = [];

        public List<New.StructuredSourceIndex> FoundIn { get; } = [];

        public List<New.StructuredSourceIndex> MatchedIn { get; } = [];

        public List<(CilInstruction Instruction, New.StructuredBlockId Target, New.StructuredMethod Method)> Targeted { get; } = [];

        public CilInstruction Find(int offset, New.StructuredSourceIndex index)
        {
            Calls.Add($"find {offset}");
            FoundIn.Add(index);
            return source;
        }

        void New.IStructuredSourceInstructionMatcher.Match(CilInstruction instruction, New.StructuredSourceIndex index)
        {
            Calls.Add($"match {instruction.Offset}");
            MatchedIn.Add(index);
        }

        void New.IStructuredBranchTargetMatcher.Match(CilInstruction instruction, New.StructuredBlockId target, New.StructuredMethod method)
        {
            Calls.Add("target");
            Targeted.Add((instruction, target, method));
            if (TargetFails)
            {
                throw new NotSupportedException();
            }
        }
    }
}
