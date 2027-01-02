// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

// A number or a vector waits in the method's temporary of its size, a floating value too.
internal sealed class ValueTemporarySelector(ITargetLayout layouts) : IValueTemporarySelector
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public int Select(MethodEmissionContext context, CliValueKind kind)
    {
        ArgumentNullException.ThrowIfNull(context);
        return kind switch
        {
            CliValueKind.I4 or CliValueKind.F4 => context.NumericTemporaryI4,
            CliValueKind.NativeInt when !_layouts.Target.UsesMemory64 => context.NumericTemporaryI4,
            CliValueKind.V128 => context.VectorScratch.Value,
            _ => context.NumericTemporaryI8,
        };
    }
}
