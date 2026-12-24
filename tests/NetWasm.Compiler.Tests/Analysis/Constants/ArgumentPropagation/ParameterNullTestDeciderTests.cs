// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ParameterNullTestDeciderTests
{
    private static Dictionary<int, CilInstruction> Decide(params CilInstruction[] instructions)
    {
        var decider = new ParameterNullTestDecider();
        return decider.Decide([.. instructions], 0, [new ScalarConstant.NonNull(), Int(1)]);
    }

    private static CilOperation[] Operations(Dictionary<int, CilInstruction> decided) =>
        [.. decided.OrderBy(static pair => pair.Key).Select(static pair => pair.Value.Operation)];

    private static CilInstruction Load(int offset = 0) => At(offset, CilOperation.LoadArgument, 0);

    [Fact]
    public void DecidesTheBranchesOnTheArgument()
    {
        Assert.Equal([CilOperation.Nop, CilOperation.Branch], Operations(Decide(Load(), Branch(1, CilOperation.BranchIfTrue, 9))));
        Assert.Equal([CilOperation.Nop, CilOperation.Nop], Operations(Decide(Load(), Branch(1, CilOperation.BranchIfFalse, 9))));
        var kept = Decide(Load(), Instruction(1, CilOperation.Duplicate), Branch(2, CilOperation.BranchIfTrue, 9));
        Assert.Equal([1, 2], kept.Keys.Order());
        Assert.Equal([CilOperation.Nop, CilOperation.Branch], Operations(kept));
    }

    [Theory]
    [InlineData(CilOperation.CompareEqual, 0)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 1)]
    public void DecidesAComparisonWithNull(CilOperation compare, int result)
    {
        var decided = Decide(Load(), Instruction(1, CilOperation.LoadNull), Instruction(2, compare));

        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.LoadInt32], Operations(decided));
        Assert.Equal(new CilOperand.ConstantI4(result), decided[2].Operand);
    }

    [Fact]
    public void LeavesWhatIsNotATestOrIsEnteredFromElsewhere()
    {
        Assert.Empty(Decide(At(0, CilOperation.LoadArgument, 1), Branch(1, CilOperation.BranchIfTrue, 9)));
        Assert.Empty(Decide(At(0, CilOperation.LoadArgument, 5), Branch(1, CilOperation.BranchIfTrue, 9)));
        Assert.Empty(Decide(Load(), Instruction(1, CilOperation.Return)));
        Assert.Empty(Decide(Load(), Branch(1, CilOperation.BranchIfTrue, 9), Branch(2, CilOperation.Branch, 1)));
        Assert.Empty(Decide(Load(), Instruction(1, CilOperation.Duplicate)));
        Assert.Empty(Decide(Load(), Instruction(1, CilOperation.Duplicate), Branch(2, CilOperation.BranchIfTrue, 9),
            Branch(3, CilOperation.Branch, 2)));
        Assert.Empty(Decide(Load(), Instruction(1, CilOperation.LoadNull), Instruction(2, CilOperation.Add)));
        var decider = new ParameterNullTestDecider();
        Assert.Empty(decider.Decide([Load(), Branch(1, CilOperation.BranchIfTrue, 9)], 0, [null]));
    }
}
