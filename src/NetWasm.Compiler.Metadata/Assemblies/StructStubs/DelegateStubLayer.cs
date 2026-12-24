// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.Assemblies.StructStubs;

// The method a delegate over a native function calls, beside the delegate type's Invoke with its token and the high bit set:
// it marshals as a P/Invoke of the same declaration does and calls the pointer its first argument holds. Only a program that
// converts a pointer to the type compiles it. A generic delegate type has none, as desktop .NET refuses it.
internal sealed class DelegateStubLayer : IDelegateStubLayer
{
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly INativeStructLayoutPlannerFactory _layouts;
    private readonly INativeMarshallingStubPlanner _stubs;
    private readonly INativeDelegateDeclarationReader _declarations;

    public DelegateStubLayer(INativeStructLayoutPlannerFactory layouts, INativeMarshallingStubPlanner stubs,
        INativeDelegateDeclarationReader declarations)
    {
        _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
        _stubs = stubs ?? throw new ArgumentNullException(nameof(stubs));
        _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    }

    public void Lay(AssemblyDefinitions definitions, int token, INativeStructSource structs)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(structs);
        var invoke = definitions.Methods[token];
        // A token with the high bit set is another stub's.
        if (token < 0 || invoke is not { Name: "Invoke", HasBody: false } ||
            definitions.Types[invoke.DeclaringType.MetadataToken].GenericArity != 0)
        {
            return;
        }
        // Of the methods with this name and no body, the runtime implements only a delegate's.
        var method = definitions.Reader.GetMethodDefinition(MetadataTokens.MethodDefinitionHandle(token));
        if ((method.ImplAttributes & MethodImplAttributes.CodeTypeMask) != MethodImplAttributes.Runtime) return;
        var parameters = invoke.Signature.ParameterSignatureTypes;
        var declaration = _declarations.Read(definitions.Reader, method, parameters.Length);
        // Without runtime marshalling, or with nothing to marshal, the function takes Invoke's own types.
        var native = invoke.DisablesRuntimeMarshalling ? null : _stubs.Plan(invoke.Signature, declaration, _layouts.Create(structs));
        var key = new EntityKey(definitions.Identity, NativeMarshallingStubSignature.NativeMethodToken(token));
        // Native code can pass no managed reference: every one is a pointer here, but not without runtime marshalling. Whether the
        // callback converts its arguments is known once every assembly is read (NativeCallbackFinder).
        var passed = native ?? invoke.Signature;
        var callback = declaration.UnsupportedCallingConvention is null &&
            passed.ParameterTypes.Add(passed.ReturnType).All(static type => type != CliValueKind.ManagedReference)
            ? LayCallback(definitions, invoke, passed)
            : (EntityKey?)null;
        definitions.Methods[token] = invoke with { NativeDelegateStub = key, NativeDelegateCallback = callback };
        definitions.Methods[key.MetadataToken] = new MethodDefinitionModel(key, invoke.DeclaringType, "<native>Invoke", IsStatic: true,
            new MethodSignatureModel(invoke.Signature.ReturnSignatureType, [Object, .. parameters]), RelativeVirtualAddress: 0)
        {
            NativeMarshallingStub = new(key)
            {
                FunctionPointer = new(passed, declaration) { HeldByFirstArgument = true },
            },
            DisablesRuntimeMarshalling = invoke.DisablesRuntimeMarshalling,
            IsStackTraceHidden = true,
        };
    }

    // It takes the native arguments, a by-reference one as the pointer native code passes, and then the pointer that was called.
    private static EntityKey LayCallback(AssemblyDefinitions definitions, MethodDefinitionModel invoke, MethodSignatureModel native)
    {
        var key = new EntityKey(definitions.Identity, NativeMarshallingStubSignature.DelegateCallbackToken(invoke.Key.MetadataToken));
        definitions.Methods[key.MetadataToken] = new MethodDefinitionModel(key, invoke.DeclaringType, "<native>InvokeCallback", IsStatic: true,
            new MethodSignatureModel(native.ReturnSignatureType,
                [.. native.ParameterSignatureTypes.Select(static type => type.Shape == CliTypeShape.ManagedByReference ? Pointer : type), Pointer]),
            RelativeVirtualAddress: 0)
        {
            NativeDelegateCallbackOf = invoke.Key,
            NativeCallback = new([], EntryPoint: null, IsVarArg: false, HasUnsupportedNamedArguments: false),
            DisablesRuntimeMarshalling = invoke.DisablesRuntimeMarshalling,
            IsStackTraceHidden = true,
        };
        return key;
    }
}
