// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal sealed class TypeTestReader : ITypeTestReader
{
    public CliTypeIdentity? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction is
        {
            Operation: CilOperation.IsInstance or CilOperation.CastClass or CilOperation.UnboxAny,
            Operand: CilOperand.TypeIdentity { Value: { ContainsGenericParameters: false } target },
        } && (instruction.Operation != CilOperation.UnboxAny || target is { IsValueType: false, StackKind: CliValueKind.ManagedReference })
            ? target
            : null;
    }
}
