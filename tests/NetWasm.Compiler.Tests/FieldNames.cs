// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The two names IL gives a field.
internal static class FieldNames
{
    // The body with each field named by its definition, as IL names those of a type that is not generic.
    public static CilMethodBody ByDefinition(CilMethodBody body) => body with
    {
        Instructions = [.. body.Instructions.Select(static instruction => instruction.Operand is CilOperand.FieldInstance { Value: var field }
            ? instruction with { Operand = new CilOperand.Entity(field.Definition.Key) }
            : instruction)],
    };
}
