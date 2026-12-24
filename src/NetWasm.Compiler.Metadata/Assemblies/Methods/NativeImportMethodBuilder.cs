// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeImports;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal sealed class NativeImportMethodBuilder : INativeImportMethodBuilder
{
    private readonly INativeImportBinder _nativeBinding;
    private readonly INativeMarshallingStubPlanner _stubs;
    private readonly INativeVariadicSignatureLowerer _variadics;

    public NativeImportMethodBuilder(INativeImportBinder nativeBinding, INativeMarshallingStubPlanner stubs,
        INativeVariadicSignatureLowerer variadics)
    {
        _nativeBinding = nativeBinding ?? throw new ArgumentNullException(nameof(nativeBinding));
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
        _variadics = variadics ?? throw new ArgumentNullException(nameof(variadics));
    }

    public NativeImportMethods Build(AssemblyDefinitionTables tables, EntityKey declaringType, bool isGeneric, EntityKey key,
        string name, MethodSignatureModel signature)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(signature);
        if (!tables.NativeImports.TryGetValue(key.MetadataToken, out var import)) return NativeImportMethods.None;
        if (!_nativeBinding.Binds(import)) return NativeImportMethods.None with { Binds = false };
        // A bound P/Invoke that takes runtime marshalling, or one of the fixed-signature declarations of a C variadic
        // function, compiles to a stub over an inner native method. One the stub cannot express (CLI varargs, HRESULT
        // translation, [MarshalAs], generics) stays an import, which the native declaration validator rejects.
        var variadic = tables.VariadicCalls.GetValueOrDefault(key.MetadataToken);
        if (!import.IsVarArg && !import.TranslatesHResult && !import.HasMarshalling && !isGeneric &&
            StubSignature(signature, import, variadic, tables.DisablesRuntimeMarshalling) is { } native)
        {
            var nativeKey = new EntityKey(key.Assembly, NativeMarshallingStubSignature.NativeMethodToken(key.MetadataToken));
            return new(true, new(nativeKey) { Variadic = variadic }, null,
            [
                new(nativeKey, declaringType, name, IsStatic: true, native, RelativeVirtualAddress: 0)
                {
                    NativeImport = import,
                    IsStackTraceHidden = true,
                },
            ]);
        }
        if (!NativeImportForwarders.Needs(signature)) return NativeImportMethods.None;
        // A raw import taking or returning a value type by value gets a forwarder with the managed convention, which
        // delegates and function pointers bound to the import bind instead (NativeImportForwarders).
        var forwarder = new EntityKey(key.Assembly, NativeImportForwarders.Token(key.MetadataToken));
        return new(true, null, forwarder,
        [
            new(forwarder, declaringType, name, IsStatic: true, signature, RelativeVirtualAddress: 0)
            {
                ForwardsNativeImport = key,
                IsStackTraceHidden = true,
            },
        ]);
    }

    // The native signature a P/Invoke's stub calls, or null when it compiles to a plain import: a variadic call's fixed
    // parameters and buffer, or the runtime-marshalled signature, which disabled runtime marshalling leaves out (a
    // variadic call under it passes only blittable values).
    private MethodSignatureModel? StubSignature(MethodSignatureModel signature, NativeImportDeclaration import,
        NativeVariadicCall? variadic, bool disablesRuntimeMarshalling) => variadic switch
        {
            not null when !disablesRuntimeMarshalling || _stubs.Plan(signature, import: null, structs: null) is null =>
                _variadics.Lower(signature, variadic),
            null when !disablesRuntimeMarshalling => _stubs.Plan(signature, import, structs: null),
            _ => null,
        };
}
