// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

internal static class CilCallTarget
{
    // The method a call, ldftn or newobj names, by definition.
    public static EntityKey? CalledMethod(this CilOperand operand) => operand switch
    {
        CilOperand.Entity entity => entity.Key,
        CilOperand.MethodInstance instance => instance.Value.Definition.Key,
        _ => null,
    };
}
