// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// The methods are found in the core library's own metadata, not through the program's type descriptors. A method's key
// rests only on the core library's shape, which every compiled unit's input holds, so finding one is no unit query.
// Found through the recorded descriptor table and kept for the worker, the table would be recorded only by the first
// method each worker emits, so which units hold it would depend on scheduling.
internal sealed class CoreLibraryMethods : ICoreLibraryMethods
{
    private static readonly CliTypeIdentity ObjectType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly Lazy<EntityKey> _objectEqualsByFirst;
    private readonly Lazy<EntityKey> _objectGetValueHashCode;
    private readonly Lazy<EntityKey> _enumFormat;

    public CoreLibraryMethods(ITypeDefinitionResolver types, IMethodRepository methods)
    {
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(methods);
        var objectType = new Lazy<TypeDefinitionModel>(() => types.ResolveTypeIdentity(ObjectType));
        _objectEqualsByFirst = new(() => Find(objectType.Value, methods,
            static method => method.Name == "EqualsByFirst" && method.IsStatic &&
                method.Signature.ParameterTypes.Length == 2,
            "EqualsByFirst", "as a static method of 2 parameter(s)"));
        _objectGetValueHashCode = new(() => Find(objectType.Value, methods,
            static method => method.Name == "GetValueHashCode" && method.IsStatic &&
                method.Signature.ParameterTypes.Length == 1,
            "GetValueHashCode", "as a static method of 1 parameter(s)"));
        // EnumAlgorithms is defined beside System.Object, in the core library.
        _enumFormat = new(() => Find(
            types.ResolveTypeIdentity(CliTypeIdentity.Named(
                objectType.Value.Key.Assembly, "System", "EnumAlgorithms", isValueType: false)),
            methods,
            static method => method.Name == "Format" && method.IsStatic &&
                method.Signature.ParameterSignatureTypes.Length == 3 &&
                method.Signature.ParameterSignatureTypes[0].StackKind == CliValueKind.NativeInt,
            "Format", "as a static method of 3 parameter(s) taking a native int first"));
    }

    public EntityKey ObjectEqualsByFirst => _objectEqualsByFirst.Value;

    public EntityKey ObjectGetValueHashCode => _objectGetValueHashCode.Value;

    public EntityKey EnumFormat => _enumFormat.Value;

    private static EntityKey Find(TypeDefinitionModel type, IMethodRepository methods,
        Func<MethodDefinitionModel, bool> matches, string member, string shape) =>
        type.Methods.Select(methods.GetMethod).ContractMember(matches, type.FullName, member, shape).Key;
}
