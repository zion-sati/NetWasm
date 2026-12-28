// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// What a delegate or a function pointer runs is known only when it is called, and it may be code of the app.
internal sealed class IndirectCallEffectFinder : IInitialValueEffectFinder
{
    public string? Find(InitialValueCode code, int index, InitialValueScope scope)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(scope);
        var instruction = code.Instructions[index];
        return instruction.Operation switch
        {
            CilOperation.CallIndirect => "calls a function pointer, which may run code of the app",
            CilOperation.Call or CilOperation.CallVirtual when IsOfDelegate(scope.Metadata.Methods.GetMethod(CilOperands.MethodKey(instruction.Operand)), scope.Metadata) =>
                "calls a delegate, which may run code of the app",
            _ => null,
        };
    }

    // The methods that a call finds on a delegate's own type run it: Invoke, BeginInvoke and EndInvoke. Its constructor is no call.
    private static bool IsOfDelegate(MethodDefinitionModel called, ProgramMetadataServices metadata) =>
        metadata.Types.GetTypeDefinition(called.DeclaringType).IsDelegate;
}
