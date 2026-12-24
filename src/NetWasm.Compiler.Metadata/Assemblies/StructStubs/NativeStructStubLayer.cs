// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// A struct that holds a bool or char at any depth passes as its native copy (NativeStructLayoutPlanner,
// NativeMarshallingStubSignature). A plain import becomes a stub, and a stub's native method takes the struct's native form
// too.
internal sealed class NativeStructStubLayer : INativeStructStubLayer
{
    private readonly INativeStructLayoutPlannerFactory _layouts;
    private readonly INativeMarshallingStubPlanner _stubs;

    public NativeStructStubLayer(INativeStructLayoutPlannerFactory layouts, INativeMarshallingStubPlanner stubs)
    {
        _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
    }

    public void Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(structs);
        // A stub's own native method, whose token has the high bit set, is already in its native form.
        if (token < 0) return;
        var methods = definitions.Methods;
        var method = methods[token];
        var stub = method.NativeMarshallingStub;
        var import = stub is { Variadic: null } ? methods[stub.NativeMethod.MetadataToken].NativeImport : method.NativeImport;
        if (import is not { IsVarArg: false, TranslatesHResult: false, HasMarshalling: false } || stub is { Variadic: not null } ||
            method.GenericArity != 0 || definitions.Types[method.DeclaringType.MetadataToken].GenericArity != 0 ||
            NativeSignature(method.Signature, import, structs) is not { } native)
        {
            return;
        }
        if (stub is not null)
        {
            methods[stub.NativeMethod.MetadataToken] = methods[stub.NativeMethod.MetadataToken] with { Signature = native };
            return;
        }
        var nativeKey = new EntityKey(definitions.Identity, NativeMarshallingStubSignature.NativeMethodToken(token));
        methods[nativeKey.MetadataToken] = new MethodDefinitionModel(
            nativeKey, method.DeclaringType, method.Name, IsStatic: true, native, RelativeVirtualAddress: 0)
        {
            NativeImport = import,
            IsStackTraceHidden = true,
        };
        methods[token] = method with { NativeImport = null, NativeMarshallingStub = new(nativeKey) };
    }

    private MethodSignatureModel? NativeSignature(MethodSignatureModel signature, NativeImportDeclaration import,
        INativeStructSource structs)
    {
        var layouts = _layouts.Create(structs);
        return _stubs.Plan(signature, import, layouts);
    }
}
