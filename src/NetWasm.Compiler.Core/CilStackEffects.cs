// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core;

// How many values an instruction pops and pushes, for the instructions whose operation (and, for an array's members or
// a member's materialization, its operand) decides it; null for the others: calls and newobj, whose effect depends on
// the method they name, and the instructions that end a block.
public static class CilStackEffects
{
    public static (int Pops, int Pushes)? Of(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Nop or CilOperation.Break or CilOperation.Constrained or CilOperation.Readonly or CilOperation.Volatile or
            CilOperation.Unaligned => (0, 0),
        CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.LoadLocal or CilOperation.LoadLocalAddress or
            CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or
            CilOperation.LoadNull or CilOperation.LoadString or CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or
            CilOperation.SizeOf or CilOperation.LoadVector128 => (0, 1),
        CilOperation.StoreArgument or CilOperation.StoreLocal or CilOperation.Pop or CilOperation.StoreStaticField or
            CilOperation.InitializeObject or CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => (1, 0),
        CilOperation.Duplicate => (1, 2),
        CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.LoadObject or CilOperation.Box or
            CilOperation.Unbox or CilOperation.UnboxAny or CilOperation.CastClass or CilOperation.IsInstance or
            CilOperation.LoadArrayLength or CilOperation.NewArray or CilOperation.Negate or CilOperation.OnesComplement or
            CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
            CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
            CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
            CilOperation.ConvertNumeric or CilOperation.CheckFinite => (1, 1),
        CilOperation.StoreField or CilOperation.StoreObject => (2, 0),
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.Divide or CilOperation.DivideUnsigned or
            CilOperation.Remainder or CilOperation.RemainderUnsigned or CilOperation.BitwiseAnd or CilOperation.BitwiseOr or
            CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned or
            CilOperation.AddChecked or CilOperation.AddCheckedUnsigned or CilOperation.SubtractChecked or
            CilOperation.SubtractCheckedUnsigned or CilOperation.MultiplyChecked or CilOperation.MultiplyCheckedUnsigned or
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
            CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or CilOperation.LoadArrayElement or
            CilOperation.LoadArrayElementAddress or CilOperation.LoadArrayElementReference => (2, 1),
        CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => (3, 0),
        CilOperation.Select => (3, 1),
        CilOperation.ShuffleConstant => (1, 1),
        CilOperation.ShufflePairConstant => (2, 1),
        // A rectangular array's members take one index per dimension, and its bounded constructor a lower bound and a
        // length per dimension; the operand is the array type.
        CilOperation.LoadRectangularArrayElement or CilOperation.LoadRectangularArrayElementAddress
            when Rank(instruction) is { } rank => (rank + 1, 1),
        CilOperation.StoreRectangularArrayElement when Rank(instruction) is { } rank => (rank + 2, 0),
        CilOperation.NewRectangularArray when Rank(instruction) is { } rank => (rank, 1),
        CilOperation.NewBoundedRectangularArray when Rank(instruction) is { } rank => (2 * rank, 1),
        CilOperation.CopyObject => (2, 0),
        CilOperation.CompareExchange => (3, 1),
        CilOperation.LoadFunction or CilOperation.DefaultValue => (0, 1),
        CilOperation.LoadVirtualFunction => (1, 1),
        // The compiler's own instructions, as the typed stack validator pops and pushes for them: a token's handle, a
        // type's facts and a span over data come from nothing; a stack allocation takes its size, an element of static
        // data its index, a type's materialization its type's number and an object's type the object; a member's
        // materialization takes its handle, and its declaring type's number too where its operand says two; an array's
        // fill takes the array, and a block copy or fill its two addresses or address and value, and size.
        CilOperation.LoadTypeToken or CilOperation.LoadFieldToken or CilOperation.LoadMethodToken or
            CilOperation.GetTypeFacts or CilOperation.CreateReadOnlySpanFromRva => (0, 1),
        CilOperation.LocalAllocate or CilOperation.LoadStaticDataElement or CilOperation.MaterializeType or
            CilOperation.GetObjectType => (1, 1),
        CilOperation.MaterializeMethod or CilOperation.MaterializeField =>
            instruction.Operand is CilOperand.Index { Value: 2 } ? (2, 1) : (1, 1),
        CilOperation.InitializeArrayData => (1, 0),
        CilOperation.CopyBlock or CilOperation.InitializeBlock => (3, 0),
        _ => null,
    };

    // What a control transfer whose effect is fixed pops and pushes, which Of leaves out: an unconditional branch and a
    // rethrow take nothing, a two-operand branch its two operands, a throw and an endfilter their one. Null for a leave,
    // an endfinally and a return, whose effect depends on the stack or the method (each walk counts them its own way),
    // and for any other instruction.
    public static (int Pops, int Pushes)? OfControlTransfer(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Branch or CilOperation.Rethrow => (0, 0),
        CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned => (2, 0),
        CilOperation.Throw or CilOperation.EndFilter => (1, 0),
        _ => null,
    };

    private static int? Rank(CilInstruction instruction) =>
        instruction.Operand is CilOperand.TypeIdentity { Value.ArrayRank: > 0 and var rank } ? rank : null;
}
