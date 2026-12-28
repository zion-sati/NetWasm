// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A store into an object or array the app has already changes it when the constructor runs, which no line of the app asks for.
// A method that takes an address in one may store into it.
internal sealed class LiveObjectEffectFinder : IInitialValueEffectFinder
{
    public string? Find(InitialValueCode code, int index, InitialValueScope scope)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(scope);
        var inputs = code.Inputs[index];
        var stores = code.Instructions[index].Operation switch
        {
            CilOperation.StoreField or CilOperation.StoreObject or CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference or
                CilOperation.StoreRectangularArrayElement or CilOperation.CopyObject or CilOperation.InitializeObject or CilOperation.CopyBlock or
                CilOperation.InitializeBlock => inputs.IsEmpty || IsLive(code, inputs[0]),
            CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject =>
                inputs.Any(input => input.Kind == CliValueKind.ManagedAddress && IsLive(code, input)),
            _ => false,
        };
        return stores ? "may change an object or array that the app has already" : null;
    }

    private static bool IsLive(InitialValueCode code, InitialValueInput input) => input.Producer is not { } producer || code.LiveObjects.Contains(producer);
}
