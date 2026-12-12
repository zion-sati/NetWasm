// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// An instruction's operation decides its effect, but for a rectangular array's members, which take one index per
// dimension (its bounded constructor a lower bound and a length per dimension; without an array type to read the rank
// from, the effect is unknown), and a member's materialization, which takes its declaring type's number too where its
// operand says two. Calls, newobj and the instructions that end a block are unknown.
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

    [Theory]
    [InlineData(CilOperation.Break, 0, 0)]
    [InlineData(CilOperation.CopyObject, 2, 0)]
    [InlineData(CilOperation.CompareExchange, 3, 1)]
    [InlineData(CilOperation.LoadFunction, 0, 1)]
    [InlineData(CilOperation.DefaultValue, 0, 1)]
    [InlineData(CilOperation.LoadVirtualFunction, 1, 1)]
    [InlineData(CilOperation.LoadTypeToken, 0, 1)]
    [InlineData(CilOperation.LoadFieldToken, 0, 1)]
    [InlineData(CilOperation.LoadMethodToken, 0, 1)]
    [InlineData(CilOperation.GetTypeFacts, 0, 1)]
    [InlineData(CilOperation.CreateReadOnlySpanFromRva, 0, 1)]
    [InlineData(CilOperation.LocalAllocate, 1, 1)]
    [InlineData(CilOperation.LoadStaticDataElement, 1, 1)]
    [InlineData(CilOperation.MaterializeType, 1, 1)]
    [InlineData(CilOperation.GetObjectType, 1, 1)]
    [InlineData(CilOperation.MaterializeMethod, 1, 1)]
    [InlineData(CilOperation.MaterializeField, 1, 1)]
    [InlineData(CilOperation.InitializeArrayData, 1, 0)]
    [InlineData(CilOperation.CopyBlock, 3, 0)]
    [InlineData(CilOperation.InitializeBlock, 3, 0)]
    public void TheOperationDecidesTheEffect(CilOperation operation, int pops, int pushes) =>
        Assert.Equal((pops, pushes), CilStackEffects.Of(Instruction(operation, new CilOperand.None())));

    [Theory]
    [InlineData(CilOperation.MaterializeMethod)]
    [InlineData(CilOperation.MaterializeField)]
    public void AMemberMaterializedWithItsDeclaringTypeTakesTwoValues(CilOperation operation)
    {
        Assert.Equal((2, 1), CilStackEffects.Of(Instruction(operation, new CilOperand.Index(2))));
        Assert.Equal((1, 1), CilStackEffects.Of(Instruction(operation, new CilOperand.Index(1))));
    }

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.NewObject)]
    [InlineData(CilOperation.Branch)]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.Switch)]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.Throw)]
    [InlineData(CilOperation.Return)]
    public void CallsAndTheInstructionsThatEndABlockAreUnknown(CilOperation operation) =>
        Assert.Null(CilStackEffects.Of(Instruction(operation, new CilOperand.None())));

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
