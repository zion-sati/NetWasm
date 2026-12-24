// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IInstanceFieldDefaults
{
    // The load of the default an instance field holds in every object when no IL writes it, or null where something
    // other than IL can give it a value or its type has no constant load.
    CilInstruction? Default(FieldDefinitionModel field);
}

// Which instance fields hold their default wherever no IL writes them: fields of classes with automatic layout (a
// struct's bits can come from memory the program reinterprets, explicit layout overlaps fields, and a sequential class
// is an interop type that native code may fill through marshalling), of a type
// whose default has a constant load, and not of the types whose objects the compiler or runtime builds without IL:
// strings and type objects (static data, or the runtime's), exceptions (a preallocated one is static data), delegates
// and tasks (lowerings and interop glue), nor fields IRuntimeWrittenFields names. A store through a reinterpreting
// cast (Unsafe.As<OtherClass>(obj).Field = value) writes another class's field and is not seen; CoreLib has none, and
// a qualification audit of folded reads is the way to catch one elsewhere.
internal sealed class InstanceFieldDefaults(
    ITypeIdentityResolver typeIdentities,
    ITypeDefinitionResolver typeDefinitions,
    IBaseTypeResolver baseTypes,
    IRuntimeWrittenFields runtimeFields,
    IConstantFieldStorageReader storages) : IInstanceFieldDefaults
{
    // The types whose objects the compiler or runtime builds without running their IL constructors.
    internal static readonly FrozenSet<string> BuiltWithoutIL = new[]
    {
        "System.String", "System.Type", "System.Exception", "System.Delegate", "System.Threading.Tasks.Task",
    }.ToFrozenSet(StringComparer.Ordinal);

    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly IRuntimeWrittenFields _runtimeFields = runtimeFields ?? throw new ArgumentNullException(nameof(runtimeFields));
    private readonly IConstantFieldStorageReader _storages = storages ?? throw new ArgumentNullException(nameof(storages));
    private readonly Dictionary<EntityKey, bool> _foldableOwners = [];

    public CilInstruction? Default(FieldDefinitionModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.IsStatic || field.IsLiteral || _runtimeFields.IsWritten(field) || !FoldableOwner(field.DeclaringType) ||
            _storages.Read(field.SignatureType) is not { } storage)
        {
            return null;
        }

        var (reference, type) = storage;
        return StaticFieldConstantLoads.Load(reference, type, StaticFieldConstantLoads.StackKind(reference, type), 0, 0);
    }

    private bool FoldableOwner(EntityKey owner)
    {
        if (_foldableOwners.TryGetValue(owner, out var foldable)) return foldable;
        var identity = _typeIdentities.GetTypeIdentity(owner);
        var definition = _typeDefinitions.ResolveTypeIdentity(identity);
        foldable = !definition.IsValueType && !definition.IsInterface && definition.LayoutKind == CliTypeLayoutKind.Auto;
        for (CliTypeIdentity? current = identity; foldable && current is not null; current = _baseTypes.Resolve(current))
        {
            var type = _typeDefinitions.ResolveTypeIdentity(current);
            foldable = !BuiltWithoutIL.Contains(type.FullName);
            // A generic definition's base type is resolved through its instantiation over its own parameters.
            if (type.GenericArity != 0 && current.Shape != CliTypeShape.GenericInstantiation)
            {
                current = CliTypeIdentity.GenericInstantiation(current,
                    [.. Enumerable.Range(0, type.GenericArity).Select(index => CliTypeIdentity.GenericParameter(false, index))]);
            }
        }

        _foldableOwners.Add(owner, foldable);
        return foldable;
    }
}
