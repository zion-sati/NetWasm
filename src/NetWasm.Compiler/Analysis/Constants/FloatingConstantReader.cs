// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// An ldc.r8's value, an ldc.r4's widened (exactly), or the floating constant the flow knows a local or argument load
// reads. A load the flow knows as an int32, a null or a reference is no floating constant.
internal sealed class FloatingConstantReader : IFloatingConstantReader
{
    public double? Read(CilInstruction instruction, ConstantValueFacts facts) => instruction switch
    {
        { Operation: CilOperation.LoadFloat64, Operand: CilOperand.ConstantF8 { Value: var value } } => value,
        { Operation: CilOperation.LoadFloat32, Operand: CilOperand.ConstantF4 { Value: var value } } => value,
        { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument } when
            facts.TryGetValue(instruction.Offset, out var known) && known.Float is not null => known.FloatingValue,
        _ => null,
    };
}
