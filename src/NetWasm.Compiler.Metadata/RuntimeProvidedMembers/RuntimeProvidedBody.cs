// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// A body the compiler provides that has no branch, local or protected region: its instructions, one offset each.
internal static class RuntimeProvidedBody
{
    public static CilMethodBody Of(MethodInstanceModel method, int maxStack,
        params (CilOperation Operation, CilOperand Operand)[] code) =>
        new(method.Definition, maxStack, [],
            [.. code.Select(static (item, offset) => new CilInstruction(offset, offset + 1, item.Operation, item.Operand))])
        {
            MethodInstance = method,
        };
}
