// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.NativeStubs;

// The native signature is the fixed parameters and the address of the buffer that holds the rest.
internal sealed class NativeVariadicSignatureLowerer : INativeVariadicSignatureLowerer
{
    private readonly INativeMarshallingStubPlanner _stubs;

    public NativeVariadicSignatureLowerer(INativeMarshallingStubPlanner stubs)
    {
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
    }

    public MethodSignatureModel Lower(MethodSignatureModel signature, NativeVariadicCall call)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(call);
        var native = _stubs.Plan(signature, import: null, structs: null) ?? signature;
        return new(native.ReturnSignatureType,
            [.. native.ParameterSignatureTypes.Take(call.FixedParameters), CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)]);
    }
}
