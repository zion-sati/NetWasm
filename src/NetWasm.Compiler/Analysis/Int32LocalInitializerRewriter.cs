// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// `ldloca x; initobj T` with an int-like T is a store of zero to x, unless another path brings the address of another local.
internal sealed class Int32LocalInitializerRewriter(INonFallthroughEntryFinder entries) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        CilInstruction[] instructions = [.. body.Instructions];
        IReadOnlySet<int>? entered = null;
        var changed = false;
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            var address = instructions[index];
            var initialize = instructions[index + 1];
            if (address.Operation != CilOperation.LoadLocalAddress ||
                address.Operand is not CilOperand.Index local ||
                initialize.Operation != CilOperation.InitializeObject ||
                initialize.Operand is not CilOperand.TypeIdentity initializedType ||
                initializedType.Value.StackKind != CliValueKind.I4 ||
                (entered ??= _entries.Find(body)).Contains(initialize.Offset))
            {
                continue;
            }
            instructions[index] = address with
            {
                Operation = CilOperation.LoadInt32,
                Operand = new CilOperand.ConstantI4(0),
            };
            instructions[index + 1] = initialize with
            {
                Operation = CilOperation.StoreLocal,
                Operand = new CilOperand.Index(local.Value),
            };
            changed = true;
        }
        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}
