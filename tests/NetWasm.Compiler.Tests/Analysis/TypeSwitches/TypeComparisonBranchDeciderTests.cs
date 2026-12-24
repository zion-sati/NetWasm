// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// A comparison tested by a brtrue or brfalse: the answer it now pushes decides that branch.
public sealed class TypeComparisonBranchDeciderTests
{
    private readonly TypeComparisonBranchDecider _decider = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();

        Assert.Throws<ArgumentNullException>(() => _decider.Decide(null!, Site(0, 1)));
        Assert.Throws<ArgumentNullException>(() => _decider.Decide(instructions, null!));
    }

    // brfalse jumps on a false answer: the comparison answers 0 (false), so it jumps, and the branch becomes a br.
    [Theory]
    [InlineData(CilOperation.BranchIfFalse, 0, CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfFalse, 1, CilOperation.Nop)]
    [InlineData(CilOperation.BranchIfTrue, 0, CilOperation.Nop)]
    [InlineData(CilOperation.BranchIfTrue, 1, CilOperation.Branch)]
    public void TheAnswerDecidesTheBranchAndGoesWithIt(CilOperation test, int answer, CilOperation decided)
    {
        var instructions = Instructions(answer, test);

        _decider.Decide(instructions, Site(0, 1));

        Assert.Equal(CilOperation.Nop, instructions[0].Operation);
        Assert.IsType<CilOperand.None>(instructions[0].Operand);
        Assert.Equal(decided, instructions[1].Operation);
        if (decided == CilOperation.Branch)
        {
            Assert.Equal(new CilOperand.BranchTarget(3), instructions[1].Operand);
        }
        else
        {
            Assert.IsType<CilOperand.None>(instructions[1].Operand);
        }
    }

    [Fact]
    public void ACompareThatNoBranchTestsIsLeftAlone()
    {
        var instructions = Instructions(0, CilOperation.BranchIfFalse);
        var before = instructions.ToImmutable();

        _decider.Decide(instructions, Site(0, -1));

        Assert.Equal(before, instructions.ToImmutable());
    }

    // A beq or bne.un is its own branch: the rewrite of the comparison decides it.
    [Fact]
    public void ABranchThatIsTheAnswerItselfIsLeftAlone()
    {
        var instructions = Instructions(0, CilOperation.BranchIfFalse);
        var before = instructions.ToImmutable();

        _decider.Decide(instructions, Site(0, 0));

        Assert.Equal(before, instructions.ToImmutable());
    }

    [Fact]
    public void AnAnswerThatIsNoConstantFails()
    {
        var instructions = Instructions(0, CilOperation.BranchIfFalse);
        instructions[0] = Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0));

        var failure = Assert.Throws<InvalidOperationException>(() => _decider.Decide(instructions, Site(0, 1)));

        Assert.Contains("tested at index 1 answers no constant", failure.Message, StringComparison.Ordinal);
    }

    private static ImmutableArray<CilInstruction>.Builder Instructions(int answer, CilOperation test)
    {
        var instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        instructions.Add(Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(answer)));
        instructions.Add(Instruction(1, test, new CilOperand.BranchTarget(3)));
        instructions.Add(Instruction(2, CilOperation.Return));
        instructions.Add(Instruction(3, CilOperation.Return));
        return instructions;
    }

    // A comparison whose answer is the instruction at the first index, tested by the branch at the second (-1 for none).
    private static TypeComparisonSite Site(int answer, int branch) =>
        new(Named("X"), [answer], [Instruction(answer, CilOperation.LoadInt32, new CilOperand.ConstantI4(0))]) { Branch = branch };
}
