// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeNames;

// typeof(T) and x.GetType() where x can be of one type only: both name the type in their operand.
internal sealed class KnownTypeObjectReader : IKnownTypeObjectReader
{
    public CliTypeIdentity? Read(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var type = instruction switch
        {
            { Operation: CilOperation.MaterializeType, Operand: CilOperand.TypeIdentity named } => named.Value,
            { Operation: CilOperation.GetObjectType, Operand: CilOperand.ExactType exact } => exact.Value,
            _ => null,
        };
        return type is null || type.ContainsGenericParameters ? null : type;
    }
}
