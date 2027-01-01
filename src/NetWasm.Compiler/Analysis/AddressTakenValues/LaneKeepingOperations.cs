// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// What may stand between a struct's load and the call that takes it by its fields: instructions that neither branch, call,
// allocate, throw nor run a class constructor.
internal static class LaneKeepingOperations
{
    internal static bool Contains(CilOperation operation) => operation is
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadArgumentAddress or CilOperation.StoreArgument or
        CilOperation.LoadLocal or CilOperation.LoadLocalAddress or CilOperation.StoreLocal or CilOperation.LoadInt32 or
        CilOperation.LoadInt64 or CilOperation.LoadFloat32 or CilOperation.LoadFloat64 or CilOperation.LoadVector128 or CilOperation.LoadNull or
        CilOperation.Duplicate or CilOperation.Pop or CilOperation.LoadField or CilOperation.LoadFieldAddress or
        CilOperation.StoreField or CilOperation.InitializeObject or
        CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
        CilOperation.BitwiseOr or CilOperation.BitwiseXor or CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or
        CilOperation.ShiftRightUnsigned or CilOperation.Negate or CilOperation.OnesComplement or
        CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
        CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt or
        CilOperation.ConvertFloat32 or CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned or
        CilOperation.ConvertNumeric or CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
        CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
        CilOperation.CompareLessThanUnsigned or CilOperation.LoadArrayLength or CilOperation.Select or
        CilOperation.ShuffleConstant or CilOperation.ShufflePairConstant;
}
