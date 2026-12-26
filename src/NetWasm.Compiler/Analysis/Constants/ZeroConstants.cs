// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A constant load that pushes the zero or null a field starts with.
internal static class ZeroConstants
{
    public static bool Loads(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 0 } } => true,
        { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: 0 } } => true,
        { Operation: CilOperation.LoadNull } => true,
        // +0.0 only: -0.0 is not the zero a field starts as.
        { Operation: CilOperation.LoadFloat32, Operand: CilOperand.ConstantF4 { Value: var single } } =>
            BitConverter.SingleToInt32Bits(single) == 0,
        { Operation: CilOperation.LoadFloat64, Operand: CilOperand.ConstantF8 { Value: var real } } =>
            BitConverter.DoubleToInt64Bits(real) == 0,
        _ => false,
    };
}
