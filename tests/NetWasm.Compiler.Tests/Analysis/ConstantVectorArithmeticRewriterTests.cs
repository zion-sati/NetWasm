// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The rewriter over a folder that takes one constant for a Negate and two for an Add, both adding the low halves up.
public sealed class ConstantVectorArithmeticRewriterTests
{
    private readonly Folder _folder = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorArithmeticRewriter(null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new ConstantVectorArithmeticRewriter(_folder, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    [Theory]
    [InlineData("array bounds")]
    [InlineData("integer checks")]
    [InlineData("array stores")]
    public void ABodyWithAProofIsLeftAlone(string proof)
    {
        var body = Body([Load(1, 0), Op(CilOperation.Negate), Op(CilOperation.Pop)]);
        body = proof switch
        {
            "array bounds" => body with { ArrayBoundsProof = new(body.Instructions, [], [], []) },
            "integer checks" => body with { IntegerCheckProof = new(body.Instructions, [], []) },
            _ => body with { ArrayStoreProof = new(body.Instructions, []) },
        };

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal(0, _folder.Asked);
    }

    [Fact]
    public void ABodyWithNothingToFoldIsLeftAlone()
    {
        var body = Body([Op(CilOperation.Negate), Load(1, 0), Op(CilOperation.Pop), Op(CilOperation.Add), Load(2, 0), Op(CilOperation.Pop)]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // ((1 + 2) + 3) negated: each result is the next call's constant, and only the last one stays.
    [Fact]
    public void AnExpressionOfConstantsBecomesOneConstant()
    {
        var rewritten = Rewriter().Rewrite(Body([
            Load(1, 0), Load(2, 0), Op(CilOperation.Add), Load(3, 0), Op(CilOperation.Add), Op(CilOperation.Negate), Op(CilOperation.Pop)]));

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadVector128, CilOperation.Pop, CilOperation.Return], Operations(rewritten));
        Assert.Equal(new CilOperand.VectorBytes(6, 0), rewritten.Instructions[1].Operand);
        Assert.Equal([0, 1, 2, 3], rewritten.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void AConstantBeneathTheOperandsStays()
    {
        var rewritten = Rewriter().Rewrite(Body([Load(9, 0), Load(1, 0), Load(2, 0), Op(CilOperation.Add), Op(CilOperation.Pop), Op(CilOperation.Pop)]));

        Assert.Equal([9L, 3L], rewritten.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.VectorBytes>().Select(static value => value.Low));
    }

    // Any other instruction ends the run of constants.
    [Fact]
    public void AnInstructionBetweenTheConstantsAndTheCallKeepsThem()
    {
        var body = Body([Load(1, 0), Load(2, 0), Op(CilOperation.Nop), Op(CilOperation.Add), Op(CilOperation.Pop)]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A branch to the first constant lands on the result; one to a later constant, or to the call, brings its own operands.
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public void OnlyABranchToTheFirstConstantLeavesTheCallToFold(int target, bool folds)
    {
        var body = Body([
            Op(CilOperation.Branch, new CilOperand.BranchTarget(target)), Load(1, 0), Load(2, 0), Op(CilOperation.Add), Op(CilOperation.Pop)]);

        var rewritten = Rewriter().Rewrite(body);

        if (!folds)
        {
            Assert.Same(body, rewritten);
            return;
        }
        Assert.Equal([CilOperation.LoadArgument, CilOperation.Branch, CilOperation.LoadVector128, CilOperation.Pop, CilOperation.Return], Operations(rewritten));
        Assert.Equal(new CilOperand.BranchTarget(2), rewritten.Instructions[1].Operand);
    }

    private static IEnumerable<CilOperation> Operations(CilMethodBody body) =>
        body.Instructions.Select(static instruction => instruction.Operation);

    private ConstantVectorArithmeticRewriter Rewriter() => new(_folder, new NonFallthroughEntryFinder());

    private sealed class Folder : IConstantVectorFolder
    {
        public int Asked { get; private set; }

        public FoldedVector? Fold(CilInstruction call, IReadOnlyList<CilOperand.VectorBytes> constants)
        {
            Asked++;
            var operands = call.Operation switch { CilOperation.Add => 2, CilOperation.Negate => 1, _ => 0 };
            return operands == 0 || operands > constants.Count
                ? null
                : new(new(constants.Skip(constants.Count - operands).Sum(static constant => constant.Low), 0), operands);
        }
    }
}
