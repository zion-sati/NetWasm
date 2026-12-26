// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// An instruction's operation decides its effect, but for a rectangular array's members, which take one index per
// dimension (its bounded constructor a lower bound and a length per dimension; without an array type to read the rank
// from, the effect is unknown), and a member's materialization, which takes its declaring type's number too where its
// operand says two. Calls, newobj and the instructions that end a block are unknown to Of; OfControlTransfer gives the
// control transfers whose effect is fixed.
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

    // The standard instructions, by ECMA-335's stack transitions: prefixes take nothing, loads push one, stores pop
    // what they store, a one-operand branch its condition, arithmetic and comparisons two for one; the compiler's own
    // select takes a condition and two values, and its constant shuffle one vector.
    [Theory]
    [InlineData(CilOperation.Nop, 0, 0)]
    [InlineData(CilOperation.Constrained, 0, 0)]
    [InlineData(CilOperation.Readonly, 0, 0)]
    [InlineData(CilOperation.Volatile, 0, 0)]
    [InlineData(CilOperation.Unaligned, 0, 0)]
    [InlineData(CilOperation.LoadArgument, 0, 1)]
    [InlineData(CilOperation.LoadArgumentAddress, 0, 1)]
    [InlineData(CilOperation.LoadLocal, 0, 1)]
    [InlineData(CilOperation.LoadLocalAddress, 0, 1)]
    [InlineData(CilOperation.LoadInt32, 0, 1)]
    [InlineData(CilOperation.LoadInt64, 0, 1)]
    [InlineData(CilOperation.LoadFloat32, 0, 1)]
    [InlineData(CilOperation.LoadFloat64, 0, 1)]
    [InlineData(CilOperation.LoadNull, 0, 1)]
    [InlineData(CilOperation.LoadString, 0, 1)]
    [InlineData(CilOperation.LoadStaticField, 0, 1)]
    [InlineData(CilOperation.LoadStaticFieldAddress, 0, 1)]
    [InlineData(CilOperation.SizeOf, 0, 1)]
    [InlineData(CilOperation.LoadVector128, 0, 1)]
    [InlineData(CilOperation.StoreArgument, 1, 0)]
    [InlineData(CilOperation.StoreLocal, 1, 0)]
    [InlineData(CilOperation.Pop, 1, 0)]
    [InlineData(CilOperation.StoreStaticField, 1, 0)]
    [InlineData(CilOperation.InitializeObject, 1, 0)]
    [InlineData(CilOperation.BranchIfTrue, 1, 0)]
    [InlineData(CilOperation.BranchIfFalse, 1, 0)]
    [InlineData(CilOperation.Duplicate, 1, 2)]
    [InlineData(CilOperation.LoadField, 1, 1)]
    [InlineData(CilOperation.LoadFieldAddress, 1, 1)]
    [InlineData(CilOperation.LoadObject, 1, 1)]
    [InlineData(CilOperation.Box, 1, 1)]
    [InlineData(CilOperation.Unbox, 1, 1)]
    [InlineData(CilOperation.UnboxAny, 1, 1)]
    [InlineData(CilOperation.CastClass, 1, 1)]
    [InlineData(CilOperation.IsInstance, 1, 1)]
    [InlineData(CilOperation.LoadArrayLength, 1, 1)]
    [InlineData(CilOperation.NewArray, 1, 1)]
    [InlineData(CilOperation.Negate, 1, 1)]
    [InlineData(CilOperation.OnesComplement, 1, 1)]
    [InlineData(CilOperation.ConvertInt32, 1, 1)]
    [InlineData(CilOperation.ConvertInt32Unsigned, 1, 1)]
    [InlineData(CilOperation.ConvertInt64, 1, 1)]
    [InlineData(CilOperation.ConvertInt64Unsigned, 1, 1)]
    [InlineData(CilOperation.ConvertNativeInt, 1, 1)]
    [InlineData(CilOperation.ConvertNativeUInt, 1, 1)]
    [InlineData(CilOperation.ConvertFloat32, 1, 1)]
    [InlineData(CilOperation.ConvertFloat64, 1, 1)]
    [InlineData(CilOperation.ConvertFloatUnsigned, 1, 1)]
    [InlineData(CilOperation.ConvertNumeric, 1, 1)]
    [InlineData(CilOperation.CheckFinite, 1, 1)]
    [InlineData(CilOperation.ShuffleConstant, 1, 1)]
    [InlineData(CilOperation.ShufflePairConstant, 2, 1)]
    [InlineData(CilOperation.StoreField, 2, 0)]
    [InlineData(CilOperation.StoreObject, 2, 0)]
    [InlineData(CilOperation.Add, 2, 1)]
    [InlineData(CilOperation.Subtract, 2, 1)]
    [InlineData(CilOperation.Multiply, 2, 1)]
    [InlineData(CilOperation.Divide, 2, 1)]
    [InlineData(CilOperation.DivideUnsigned, 2, 1)]
    [InlineData(CilOperation.Remainder, 2, 1)]
    [InlineData(CilOperation.RemainderUnsigned, 2, 1)]
    [InlineData(CilOperation.BitwiseAnd, 2, 1)]
    [InlineData(CilOperation.BitwiseOr, 2, 1)]
    [InlineData(CilOperation.BitwiseXor, 2, 1)]
    [InlineData(CilOperation.ShiftLeft, 2, 1)]
    [InlineData(CilOperation.ShiftRightSigned, 2, 1)]
    [InlineData(CilOperation.ShiftRightUnsigned, 2, 1)]
    [InlineData(CilOperation.AddChecked, 2, 1)]
    [InlineData(CilOperation.AddCheckedUnsigned, 2, 1)]
    [InlineData(CilOperation.SubtractChecked, 2, 1)]
    [InlineData(CilOperation.SubtractCheckedUnsigned, 2, 1)]
    [InlineData(CilOperation.MultiplyChecked, 2, 1)]
    [InlineData(CilOperation.MultiplyCheckedUnsigned, 2, 1)]
    [InlineData(CilOperation.CompareEqual, 2, 1)]
    [InlineData(CilOperation.CompareGreaterThanSigned, 2, 1)]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, 2, 1)]
    [InlineData(CilOperation.CompareLessThanSigned, 2, 1)]
    [InlineData(CilOperation.CompareLessThanUnsigned, 2, 1)]
    [InlineData(CilOperation.LoadArrayElement, 2, 1)]
    [InlineData(CilOperation.LoadArrayElementAddress, 2, 1)]
    [InlineData(CilOperation.LoadArrayElementReference, 2, 1)]
    [InlineData(CilOperation.StoreArrayElement, 3, 0)]
    [InlineData(CilOperation.StoreArrayElementReference, 3, 0)]
    [InlineData(CilOperation.Select, 3, 1)]
    public void TheStandardInstructionsTakeTheirOperands(CilOperation operation, int pops, int pushes) =>
        Assert.Equal((pops, pushes), CilStackEffects.Of(Instruction(operation, new CilOperand.None())));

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

    // The control transfers whose effect is fixed: their operands, and nothing pushed.
    [Theory]
    [InlineData(CilOperation.Branch, 0)]
    [InlineData(CilOperation.Rethrow, 0)]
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
    public void FixedControlTransfersTakeTheirOperands(CilOperation operation, int pops) =>
        Assert.Equal((pops, 0), CilStackEffects.OfControlTransfer(Instruction(operation, new CilOperand.None())));

    // A leave, an endfinally and a return depend on the stack or the method; anything else is not a control transfer
    // (a one-operand branch is in Of's table).
    [Theory]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.Add)]
    [InlineData(CilOperation.Call)]
    public void OtherInstructionsAreNoFixedControlTransfer(CilOperation operation) =>
        Assert.Null(CilStackEffects.OfControlTransfer(Instruction(operation, new CilOperand.None())));

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
