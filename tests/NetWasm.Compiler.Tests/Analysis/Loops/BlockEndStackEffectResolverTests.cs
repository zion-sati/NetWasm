// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The resolver over a stack effect resolver that knows only ldc.i4 (0, 1): the block-ending instructions it leaves open.
public sealed class BlockEndStackEffectResolverTests
{
    private static readonly BlockEndStackEffectResolver Resolver = new(new KnowsConstants());

    [Theory]
    [InlineData(CilOperation.Branch, 0)]
    [InlineData(CilOperation.BranchIfEqual, 2)]
    [InlineData(CilOperation.BranchIfNotEqual, 2)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 2)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 2)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 2)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 2)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 2)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 2)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 2)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 2)]
    [InlineData(CilOperation.Throw, 1)]
    [InlineData(CilOperation.EndFilter, 1)]
    [InlineData(CilOperation.Rethrow, 0)]
    public void ABlockEndTakesItsOperands(CilOperation operation, int pops) =>
        Assert.Equal((pops, 0), Resolver.Resolve(Instruction(operation), 5, returnsValue: false));

    // A leave and an endfinally empty the stack, whatever its height.
    [Theory]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.EndFinally)]
    public void ALeaveEmptiesTheStack(CilOperation operation)
    {
        Assert.Equal((5, 0), Resolver.Resolve(Instruction(operation), 5, returnsValue: false));
        Assert.Equal((0, 0), Resolver.Resolve(Instruction(operation), 0, returnsValue: false));
    }

    [Fact]
    public void AReturnTakesTheValueAMethodReturns()
    {
        Assert.Equal((1, 0), Resolver.Resolve(Instruction(CilOperation.Return), 1, returnsValue: true));
        Assert.Equal((0, 0), Resolver.Resolve(Instruction(CilOperation.Return), 1, returnsValue: false));
    }

    // The wrapped resolver's answer comes first; what neither knows stays unknown.
    [Fact]
    public void TheStackEffectResolverAnswersFirst()
    {
        Assert.Equal((0, 1), Resolver.Resolve(Instruction(CilOperation.LoadInt32), 3, returnsValue: true));
        Assert.Null(Resolver.Resolve(Instruction(CilOperation.Call), 3, returnsValue: true));
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => new BlockEndStackEffectResolver(null!));
        Assert.Throws<ArgumentNullException>(() => Resolver.Resolve(null!, 0, returnsValue: false));
    }

    private static CilInstruction Instruction(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private sealed class KnowsConstants : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) =>
            instruction.Operation == CilOperation.LoadInt32 ? (0, 1) : null;
    }
}
