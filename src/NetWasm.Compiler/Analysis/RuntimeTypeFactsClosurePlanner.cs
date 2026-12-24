// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Strategy: compute descriptor roots required by the requested runtime type facts: base types,
// generic arguments a query can return, the declaring type of every nested type, whose open
// definition is what DeclaringType returns for a nested type of a constructed generic, the open
// definition of every constructed generic type, which GetGenericTypeDefinition returns, the
// element of every array, pointer and by-reference type, which GetElementType returns, and the
// interfaces every class, struct and interface declares, which GetInterfaces returns, and every closed Nullable<T>'s T,
// which IsAssignableFrom compares a Nullable<T> target's candidate with.
internal sealed class RuntimeTypeFactsClosurePlanner(
    IBaseTypeResolver bases,
    ITypeDefinitionResolver definitions,
    ITypeIdentityResolver identities,
    IImplementedInterfaceResolver interfaces,
    INullableTypeResolver nullableTypes) : IRuntimeTypeFactsClosurePlanner
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly IImplementedInterfaceResolver _interfaces = interfaces ??
        throw new ArgumentNullException(nameof(interfaces));
    private readonly IBaseTypeResolver _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeIdentityResolver _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ImmutableArray<CliTypeIdentity> Plan(
        ImmutableArray<CliTypeIdentity> seeds,
        RuntimeTypeFactReads reads) => Plan(seeds, new RuntimeTypeFactsClosure(reads));

    public ImmutableArray<CliTypeIdentity> Plan(
        ImmutableArray<CliTypeIdentity> seeds,
        RuntimeTypeFactsClosure known)
    {
        ArgumentNullException.ThrowIfNull(known);
        var reads = known.Reads;
        var includeGenericArguments = reads.GenericArguments;
        var includeDeclaringTypes = reads.DeclaringTypes;
        var includeGenericDefinitions = reads.GenericDefinitions;
        var includeElementTypes = reads.ElementTypes;
        if (seeds.IsDefault) throw new ArgumentException("Type-fact seeds must be initialized.", nameof(seeds));
        var pending = new Queue<CliTypeIdentity>();
        var visited = known.Visited;
        // The types this plan adds to those known requires, in the order it adds them.
        var added = new List<CliTypeIdentity>();
        foreach (var type in seeds) Enqueue(type);
        while (pending.TryDequeue(out var type))
        {
            if (includeDeclaringTypes && Declaring(type) is { } declaring)
            {
                Require(declaring);
                Enqueue(declaring);
            }
            if (includeGenericDefinitions && type.Shape == CliTypeShape.GenericInstantiation)
            {
                Require(type.ElementType!);
                Enqueue(type.ElementType!);
            }
            if (includeElementTypes && HasElement(type))
            {
                Require(type.ElementType!);
            }
            if (reads.NullableUnderlyingTypes && NullableUnderlying(type) is { } underlying)
            {
                Require(underlying);
            }
            if (reads.Interfaces && DeclaresInterfaces(type))
            {
                foreach (var declared in _interfaces.GetInterfaces(type))
                {
                    if (declared.ContainsGenericParameters) continue;
                    Require(declared);
                    Enqueue(declared);
                }
            }
            if (!CanExpand(type)) continue;
            var baseType = _bases.Resolve(type);
            if (baseType is null || !CanExpand(baseType)) continue;
            Require(baseType);
            Enqueue(baseType);
        }
        return [.. added];

        void Require(CliTypeIdentity type)
        {
            if (known.Required.Add(type)) added.Add(type);
        }

        void Enqueue(CliTypeIdentity type)
        {
            if (!visited.Add(type)) return;
            pending.Enqueue(type);
            // A metadata query can observe generic arguments even when no method
            // allocates or otherwise references their runtime types.
            if (includeGenericArguments && !type.ContainsGenericParameters) Require(type);
            if (type.Shape != CliTypeShape.GenericInstantiation && type.ElementType is not null)
                Enqueue(type.ElementType);
            foreach (var argument in type.TypeArguments) Enqueue(argument);
        }

        bool DeclaresInterfaces(CliTypeIdentity type) => CanExpand(type) &&
            type.Shape is CliTypeShape.Named or CliTypeShape.Primitive or CliTypeShape.GenericInstantiation;

        bool CanExpand(CliTypeIdentity type) => !type.ContainsGenericParameters &&
            (type.Shape != CliTypeShape.Named || _definitions.ResolveTypeIdentity(type).GenericArity == 0);
    }

    private CliTypeIdentity? NullableUnderlying(CliTypeIdentity type) =>
        type.ContainsGenericParameters ? null : _nullableTypes.Resolve(type);

    private static bool HasElement(CliTypeIdentity type) => type.Shape is CliTypeShape.SzArray or CliTypeShape.Array or
        CliTypeShape.UnmanagedPointer or CliTypeShape.ManagedByReference;

    // A nested type's enclosing definition: for a nested type of a generic, its open definition.
    private CliTypeIdentity? Declaring(CliTypeIdentity type) =>
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _definitions.ResolveTypeIdentity(type).DeclaringType is { } declaring
            ? _identities.GetTypeIdentity(declaring)
            : null;
}
