// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class GenericCreationArgumentReader : IGenericCreationArgumentReader
{
    public GenericCreationArguments? Read(CilInstruction[] operations, int call)
    {
        var position = call;
        var types = new List<CliTypeIdentity>(3);
        for (var argument = 2; argument >= 0; argument--)
        {
            if (argument == 2 && position > 0 && operations[position - 1].Operation == CilOperation.LoadNull)
            {
                position--;
                continue;
            }
            if (position > 0 && operations[position - 1] is { Operation: CilOperation.CastClass, Operand: CilOperand.TypeIdentity cast } &&
                cast.Value.Shape == CliTypeShape.Named && cast.Value.FullName == "System.RuntimeType")
            {
                position--;
            }
            if (position < 2 ||
                operations[position - 1].Operation != CilOperation.MaterializeType ||
                operations[position - 2] is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity type })
            {
                return null;
            }
            position -= 2;
            types.Insert(0, type.Value);
        }
        return new(position, [.. types]);
    }
}
