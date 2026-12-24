// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// The types, methods and requests the interop import tests share.
internal static class InteropImportFixtures
{
    private const string JavaScript = "System.Runtime.InteropServices.JavaScript";

    public static readonly CliTypeIdentity StringType = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity IntType = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity VoidType = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    public static readonly CliTypeIdentity JSObjectType = CliTypeIdentity.Named(Assembly, JavaScript, "JSObject", isValueType: false);
    public static readonly CliTypeIdentity SubscriptionType = CliTypeIdentity.Named(Assembly, JavaScript, "JSSubscription", isValueType: false);

    public static readonly CliTypeIdentity TaskOfStringType = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task`1", isValueType: false), [StringType]);

    public static readonly CliTypeIdentity TaskOfSubscriptionType = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task`1", isValueType: false), [SubscriptionType]);

    // A method of the given result and parameters, which a test uses as an import, an export or a callback's target.
    public static MethodDefinitionModel Method(int token, CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        new FakeProgram().GetMethod(EntryKey) with
        {
            Key = Key(token),
            Name = "Method" + token,
            Signature = MethodSignatureModel.Create(result, parameters),
            RelativeVirtualAddress = 0,
        };

    public static MethodDefinitionModel Import(CliTypeIdentity result, params CliTypeIdentity[] parameters) =>
        Method(0x06000030, result, parameters) with { JSImport = new("imported", null) };

    public static MethodInstanceModel Instance(MethodDefinitionModel definition) =>
        new(definition, CliTypeIdentity.Named(Assembly, "Tests", "Host", isValueType: false), [], definition.Signature);

    // A host callback whose target takes the given parameters.
    public static HostCallbackDeclaration Callback(params CliTypeIdentity[] parameters) =>
        new(Key(0x06000030), 0, Instance(Method(0x06000041, VoidType, parameters)), "callback");

    // A request of the given imports, callbacks and exports; each export is a method of the given result and parameters.
    public static WasmEmissionRequest Request(
        MethodDefinitionModel? import = null,
        HostCallbackDeclaration? callback = null,
        MethodDefinitionModel? export = null)
    {
        var exports = export is null
            ? ImmutableDictionary<string, EntityKey>.Empty
            : ImmutableDictionary<string, EntityKey>.Empty.Add("exported", export.Key);
        var instances = export is null
            ? ImmutableDictionary<string, MethodInstanceModel>.Empty
            : ImmutableDictionary<string, MethodInstanceModel>.Empty.Add(Instance(export).CanonicalName, Instance(export));
        return WasmEmissionRequest.Create(
            new FakeProgram().GetMethod(EntryKey),
            ImmutableDictionary<EntityKey, StructuredMethod>.Empty,
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            [],
            exports,
            methodInstances: instances,
            jsImportMethods: import is null ? [] : [import],
            hostCallbacks: callback is null ? [] : [callback]);
    }
}
