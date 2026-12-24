// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

// CreateDelegate<TDelegate>(wrapper), for a delegate type a native function can stand behind, is new TDelegate(wrapper, stub),
// whose stub (DelegateStubLayer) calls the pointer the wrapper holds; for any other type its own body throws.
// CanExist(), which Delegate.Target asks, is false in a program that can make no such delegate, which so pays nothing for it.
internal sealed class NativeDelegateBodyBuilder : INativeDelegateBodyBuilder
{
    private readonly INativeDelegateTypeFinder _types;
    private readonly ITypeDefinitionResolver _definitions;
    private readonly IMethodRepository _methods;
    private readonly INativeDelegatePointerBodyBuilder _callbacks;
    private readonly Lazy<bool> _delegates;
    private readonly Lazy<bool> _pointers;

    public NativeDelegateBodyBuilder(INativeDelegateTypeFinder types, ITypeDefinitionResolver definitions, IMethodRepository methods, INativeDelegateUseFinder uses,
        MetadataCompilationSnapshot snapshot, INativeDelegatePointerBodyBuilder callbacks)
    {
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(snapshot);
        _types = types ?? throw new ArgumentNullException(nameof(types));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _methods = methods ?? throw new ArgumentNullException(nameof(methods));
        _delegates = new(() => uses.Finds(snapshot, "GetDelegateForFunctionPointer"));
        _pointers = new(() => uses.Finds(snapshot, "GetFunctionPointerForDelegate"));
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    }

    public CilMethodBody? Build(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return (method.DeclaringType.CoreLibFullName, method.Definition.Name) switch
        {
            ("System.Runtime.InteropServices.NativeFunctionPointerWrapper", "CreateDelegate") => Factory(method),
            ("System.Runtime.InteropServices.NativeFunctionPointerWrapper", "CanExist") when !_delegates.Value => False(method),
            ("System.Runtime.InteropServices.NativeDelegatePointer", "CanExist") when !_pointers.Value => False(method),
            ("System.Runtime.InteropServices.NativeDelegatePointer", "Create") => _callbacks.Build(method),
            _ => null,
        };
    }

    private CilMethodBody? Factory(MethodInstanceModel method)
    {
        if (method.MethodArguments is not [var type] || _types.Find(type) is not { } invoke) return null;
        var stub = _methods.GetMethod(invoke.NativeDelegateStub!.Value);
        var constructor = _definitions.ResolveTypeIdentity(type).Methods.Select(_methods.GetMethod).Single(static member => member.Name == ".ctor");
        return RuntimeProvidedBody.Of(method, maxStack: 2,
            (CilOperation.LoadArgument, new CilOperand.Index(0)),
            (CilOperation.LoadFunction, new CilOperand.MethodInstance(new(stub, type, [], stub.Signature))),
            (CilOperation.NewObject, new CilOperand.MethodInstance(new(constructor, type, [], constructor.Signature))),
            (CilOperation.Return, new CilOperand.None()));
    }

    private static CilMethodBody False(MethodInstanceModel method) => RuntimeProvidedBody.Of(method, maxStack: 1,
        (CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        (CilOperation.Return, new CilOperand.None()));
}
