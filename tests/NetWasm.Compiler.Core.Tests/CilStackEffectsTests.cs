// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// A rectangular array's members take one index per dimension and its bounded constructor a lower bound and a length per
// dimension; without an array type to read the rank from, the effect is unknown.
public sealed class CilStackEffectsTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    [Theory]
    [InlineData(CilOperation.LoadRectangularArrayElement, 2, 3, 1)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, 3, 4, 1)]
    [InlineData(CilOperation.StoreRectangularArrayElement, 2, 4, 0)]
    [InlineData(CilOperation.NewRectangularArray, 2, 2, 1)]
    [InlineData(CilOperation.NewBoundedRectangularArray, 3, 6, 1)]
    public void RectangularArrayMembersFollowTheRank(CilOperation operation, int rank, int pops, int pushes) =>
        Assert.Equal((pops, pushes), CilStackEffects.Of(Instruction(operation, new CilOperand.TypeIdentity(CliTypeIdentity.Array(Int32, rank)))));

    [Theory]
    [InlineData(CilOperation.LoadRectangularArrayElement)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress)]
    [InlineData(CilOperation.StoreRectangularArrayElement)]
    [InlineData(CilOperation.NewRectangularArray)]
    [InlineData(CilOperation.NewBoundedRectangularArray)]
    public void WithoutAnArrayTypeTheEffectIsUnknown(CilOperation operation)
    {
        Assert.Null(CilStackEffects.Of(Instruction(operation, new CilOperand.TypeIdentity(Int32))));
        Assert.Null(CilStackEffects.Of(Instruction(operation, new CilOperand.None())));
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
