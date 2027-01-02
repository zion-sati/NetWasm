// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.Assemblies.Interop;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

internal sealed class MethodDefinitionReader : IMethodDefinitionReader
{
    private readonly IInteropDeclarationReader _interop;
    private readonly IRuntimeAsyncDeclarationReader _runtimeAsync;
    private readonly IRuntimeAsyncMethodBuilder _runtimeAsyncMethods;
    private readonly INativeImportMethodBuilder _nativeMethods;
    private readonly INativeCallbackDeclarationReader _nativeCallbacks;
    private readonly IUnsafeAccessorDeclarationReader _unsafeAccessors;
    private readonly IAttributeFinder _attributes;
    private readonly JavaScriptImportBinding _host;

    public MethodDefinitionReader(
        IInteropDeclarationReader interop,
        IRuntimeAsyncDeclarationReader runtimeAsync,
        IRuntimeAsyncMethodBuilder runtimeAsyncMethods,
        INativeImportMethodBuilder nativeMethods,
        INativeCallbackDeclarationReader nativeCallbacks,
        IUnsafeAccessorDeclarationReader unsafeAccessors,
        IAttributeFinder attributes,
        JavaScriptImportBinding host)
    {
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        _runtimeAsync = runtimeAsync ?? throw new ArgumentNullException(nameof(runtimeAsync));
        _runtimeAsyncMethods = runtimeAsyncMethods ?? throw new ArgumentNullException(nameof(runtimeAsyncMethods));
        _nativeMethods = nativeMethods ?? throw new ArgumentNullException(nameof(nativeMethods));
        _nativeCallbacks = nativeCallbacks ?? throw new ArgumentNullException(nameof(nativeCallbacks));
        _unsafeAccessors = unsafeAccessors ?? throw new ArgumentNullException(nameof(unsafeAccessors));
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public ImmutableArray<MethodDefinitionModel> Read(AssemblyDefinitionTables tables, DeclaringTypeFacts type,
        MethodDefinitionHandle handle)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var reader = tables.Reader;
        var method = reader.GetMethodDefinition(handle);
        var decoded = method.DecodeSignature(tables.Signatures, genericContext: null);
        var key = new EntityKey(tables.Identity, tables.Tokens.Of(handle));
        var name = tables.Names.Of(handle, reader.GetString(method.Name));
        var signature = new MethodSignatureModel(decoded.ReturnType, decoded.ParameterTypes);
        var interop = _interop.Read(reader, method, key, name, signature);
        var genericArity = method.GetGenericParameters().Count;
        var runtimeAsync = _runtimeAsync.Read(tables, type.IsValueType, handle, decoded.ReturnType);
        var native = _nativeMethods.Build(tables, type.Key, genericArity != 0 || type.IsGeneric, key, name, signature);
        var nativeImport = tables.NativeImports.GetValueOrDefault(key.MetadataToken);
        var isCoreLibrary = tables.Identity.Name == CoreLibrary.Name;
        var access = method.Attributes & MethodAttributes.MemberAccessMask;
        var model = new MethodDefinitionModel(
            key,
            type.Key,
            name,
            (method.Attributes & MethodAttributes.Static) != 0,
            signature,
            interop.SetsGeneratedBodyAside ? 0 : method.RelativeVirtualAddress)
        {
            JSImport = interop.Import,
            UnboundJSImport = interop.UnboundImport,
            JSExport = interop.Export,
            DeclinedJavaScriptBinding = interop.Declined,
            WitImport = interop.WitImport,
            WitExport = interop.WitExport,
            WitPostReturn = interop.WitPostReturn,
            NativeImport = native is { Binds: true, Stub: null } ? nativeImport : null,
            UnboundNativeImport = native.Binds ? null : nativeImport,
            NativeMarshallingStub = native.Stub,
            NativeImportForwarder = native.Forwarder,
            NativeCallback = _nativeCallbacks.Read(reader, method),
            DisablesRuntimeMarshalling = tables.DisablesRuntimeMarshalling,
            UnsafeAccessor = _unsafeAccessors.Read(reader, method),
            GenericArity = genericArity,
            IsPublic = access == MethodAttributes.Public,
            IsPrivate = access == MethodAttributes.Private,
            IsVirtual = (method.Attributes & MethodAttributes.Virtual) != 0,
            IsNewSlot = (method.Attributes & MethodAttributes.NewSlot) != 0,
            IsFinal = (method.Attributes & MethodAttributes.Final) != 0,
            IsAbstract = (method.Attributes & MethodAttributes.Abstract) != 0,
            PreservesBaseOverrides = Has("System.Runtime.CompilerServices.PreserveBaseOverridesAttribute"),
            IsAggressiveInlining = (method.ImplAttributes & MethodImplAttributes.AggressiveInlining) != 0,
            IsNoInlining = (method.ImplAttributes & MethodImplAttributes.NoInlining) != 0,
            IsSynchronized = (method.ImplAttributes & MethodImplAttributes.Synchronized) != 0,
            IsStackTraceHidden = type.IsStackTraceHidden || Has("System.Diagnostics.StackTraceHiddenAttribute"),
            // The JIT honors the attribute only in the core library, whose internal type it is.
            IsIntrinsic = isCoreLibrary && Has("System.Runtime.CompilerServices.IntrinsicAttribute"),
            // The core library's marker is internal to it, as IntrinsicAttribute is, and means something only where no
            // JavaScript host runs the program.
            RequiresJavaScriptHost = interop.RequiresHost || !_host.BindsToHost && isCoreLibrary &&
                Has("System.Runtime.InteropServices.JavaScript.JavaScriptHostOnlyAttribute"),
            IsDelegateAsynchronousCall =
                (method.ImplAttributes & MethodImplAttributes.CodeTypeMask) == MethodImplAttributes.Runtime &&
                name is "BeginInvoke" or "EndInvoke",
            IsRuntimeAsync = runtimeAsync.IsRuntimeAsync,
            RuntimeAsyncBody = runtimeAsync.Body,
            StateMachineMoveNext = runtimeAsync.StateMachineMoveNext,
            AsyncIteratorMoveNext = runtimeAsync.IteratorMember is { Dispose: false } moveNextAsync
                ? new EntityKey(tables.Identity, tables.Tokens.Of(moveNextAsync.MoveNext))
                : null,
            AsyncIteratorDisposeOf = runtimeAsync.IteratorMember is { Dispose: true } disposeAsync
                ? new EntityKey(tables.Identity, tables.Tokens.Of(disposeAsync.MoveNextAsync))
                : null,
        };
        return [.. native.Added, model, .. _runtimeAsyncMethods.Build(model)];

        bool Has(string attribute) => _attributes.Find(reader, method.GetCustomAttributes(), attribute) is not null;
    }
}
