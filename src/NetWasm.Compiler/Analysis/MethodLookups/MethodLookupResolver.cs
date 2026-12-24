// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The most derived method of that name whose parameter types are exactly the lookup's; a private or static one only on the
// type itself. Declined where the binder would choose among others.
internal sealed class MethodLookupResolver(
    ILookupTypeChainReader chains,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IDeclaredMethodResolver declaredMethods,
    ILookupArgumentMatcher arguments) : IMemberLookupResolver
{
    private readonly ILookupTypeChainReader _chains = chains ??
        throw new ArgumentNullException(nameof(chains));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IDeclaredMethodResolver _declaredMethods = declaredMethods ??
        throw new ArgumentNullException(nameof(declaredMethods));
    private readonly ILookupArgumentMatcher _arguments = arguments ??
        throw new ArgumentNullException(nameof(arguments));

    public LookupAnswer Resolve(CliTypeIdentity runtimeType, MemberLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(runtimeType);
        ArgumentNullException.ThrowIfNull(lookup);
        // An array's runtime-provided Get, Set and Address, whose indices are ints, are methods no class lists.
        if (runtimeType.Shape is CliTypeShape.Array or CliTypeShape.SzArray &&
            lookup.Name is "Get" or "Set" or "Address" &&
            lookup.Parameters.Take(lookup.Name == "Set" ? lookup.Parameters.Length - 1 : lookup.Parameters.Length)
                .All(parameter => parameter.CanonicalName == "primitive:i4"))
        {
            return LookupAnswer.Declined;
        }
        var overloaded = false;
        foreach (var type in _chains.Read(runtimeType))
        {
            var declaration = Declare(type, lookup);
            if (declaration.Generic)
            {
                return LookupAnswer.Declined;
            }
            overloaded |= declaration.Overloaded;
            if (declaration.Method is { } method && (!declaration.OwnTypeOnly || type.Equals(runtimeType)))
            {
                return new(LookupMember.Of(type, method, declaration.OwnTypeOnly), false);
            }
            if ((lookup.Flags & LookupFlags.DeclaredOnly) != 0)
            {
                break;
            }
        }
        return new(null, overloaded);
    }

    // What one class declares for a lookup: its method of that name, staticness, accessibility and exact parameter
    // types; whether it has another of that name and parameter count; and whether one is generic.
    private Declaration Declare(CliTypeIdentity type, MemberLookup lookup)
    {
        MethodInstanceModel? found = null;
        var ownTypeOnly = false;
        var overloaded = false;
        var generic = false;
        foreach (var definition in _typeDefinitions.ResolveTypeIdentity(type).Methods.Select(_methods.GetMethod))
        {
            if (definition.Name != lookup.Name ||
                (lookup.Flags & (definition.IsStatic ? LookupFlags.Static : LookupFlags.Instance)) == 0 ||
                (lookup.Flags & (definition.IsPublic ? LookupFlags.Public : LookupFlags.NonPublic)) == 0)
            {
                continue;
            }
            if (definition.GenericArity != 0)
            {
                generic = true;
                continue;
            }
            var method = _declaredMethods.Resolve(type, definition);
            if (method.Signature.ParameterSignatureTypes.Length != lookup.Parameters.Length)
            {
                continue;
            }
            if (method.Signature.ParameterSignatureTypes.SequenceEqual(lookup.Parameters))
            {
                found = method;
                ownTypeOnly = definition.IsPrivate || definition.IsStatic;
            }
            else
            {
                overloaded |= method.Signature.ParameterSignatureTypes.Zip(lookup.Parameters).All(pair => _arguments.Matches(pair.First, pair.Second));
            }
        }
        return new(found, ownTypeOnly, overloaded, generic);
    }

    private sealed record Declaration(MethodInstanceModel? Method, bool OwnTypeOnly, bool Overloaded, bool Generic);
}
