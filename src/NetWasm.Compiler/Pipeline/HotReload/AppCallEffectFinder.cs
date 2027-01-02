// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// Code of the app's own may have an effect its author expects as the app starts. A library's has none that depends on when it runs.
internal sealed class AppCallEffectFinder : IInitialValueEffectFinder
{
    public string? Find(InitialValueCode code, int index, InitialValueScope scope)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(scope);
        var instruction = code.Instructions[index];
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject)) return null;
        var called = CilOperands.MethodKey(instruction.Operand);
        return scope.App.Contains(called.Assembly.Name)
            ? $"runs {scope.Metadata.Symbols.Format(scope.Metadata.Methods.GetMethod(called))}, which is code of the app"
            : null;
    }
}
