// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

// CoreCLR's rule (MethodTable::FindDefaultInterfaceImplementation). Only the interfaces the type has can give a body: the
// declaring interface its own, and one that derives from it the body of its MethodImpl. Bodies for the interface exactly come
// first, and two that are unrelated leave the type without one. With none, those on interfaces variance converts to it count,
// each running with its own interface's type arguments, and the first of the unrelated ones runs.
internal sealed class DefaultImplementationFinder(
    IExplicitImplementationFinder explicitImplementations,
    IInterfaceMapReader interfaceMaps,
    IBaseTypeResolver baseTypes,
    ITypeRelationshipClassifier relationships,
    IMethodArgumentBinder arguments) : IDefaultImplementationFinder
{
    private readonly IExplicitImplementationFinder _explicitImplementations =
        explicitImplementations ?? throw new ArgumentNullException(nameof(explicitImplementations));
    private readonly IInterfaceMapReader _interfaceMaps = interfaceMaps ?? throw new ArgumentNullException(nameof(interfaceMaps));
    private readonly IBaseTypeResolver _baseTypes = baseTypes ?? throw new ArgumentNullException(nameof(baseTypes));
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly IMethodArgumentBinder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration)
    {
        var interfaces = InterfacesFromTheTypeUp(type);
        var exact = MostSpecific(interfaces, declaration, variant: false);
        if (exact.Count > 0)
            return exact.Count == 1 ? exact[0].Body : null;
        var variant = MostSpecific(interfaces, declaration, variant: true);
        if (variant.Count > 0)
            return variant[0].Body;
        // An array has generic interfaces that no type lists.
        return declaration.Definition.IsAbstract ? null : declaration;
    }

    private List<(CliTypeIdentity Owner, MethodInstanceModel Body)> MostSpecific(
        List<CliTypeIdentity> interfaces, MethodInstanceModel declaration, bool variant)
    {
        var specific = new List<(CliTypeIdentity Owner, MethodInstanceModel Body)>();
        foreach (var owner in interfaces)
        {
            if (Body(owner, declaration, variant) is not { } body ||
                specific.Exists(other => IsMoreSpecific(other.Owner, owner)))
            {
                continue;
            }
            // It takes the place of the first it is more specific than, which decides between unrelated ones.
            var place = specific.FindIndex(other => IsMoreSpecific(owner, other.Owner));
            if (place < 0)
            {
                specific.Add((owner, body));
                continue;
            }
            specific[place] = (owner, body);
            specific.RemoveAll(other => IsMoreSpecific(owner, other.Owner));
        }
        return specific;
    }

    private MethodInstanceModel? Body(CliTypeIdentity owner, MethodInstanceModel declaration, bool variant)
    {
        if (!Definition(owner).Equals(Definition(declaration.DeclaringType)))
            return _explicitImplementations.Find(owner, declaration, variant);
        if (declaration.Definition.IsAbstract)
            return null;
        if (owner.Equals(declaration.DeclaringType))
            return declaration;
        return variant && _relationships.Classify(owner, declaration.DeclaringType).IsAssignmentCompatible
            ? _arguments.Bind(declaration with { DeclaringType = owner }, declaration.MethodArguments)
            : null;
    }

    // Two instances of one interface are never more specific than each other, even where one converts to the other.
    private bool IsMoreSpecific(CliTypeIdentity type, CliTypeIdentity other) =>
        !Definition(type).Equals(Definition(other)) && _relationships.Classify(type, other).IsAssignmentCompatible;

    private static CliTypeIdentity Definition(CliTypeIdentity type) =>
        type.Shape == CliTypeShape.GenericInstantiation ? type.ElementType! : type;

    // The interfaces each type adds to its base's, from the type up.
    private List<CliTypeIdentity> InterfacesFromTheTypeUp(CliTypeIdentity type)
    {
        var ordered = new List<CliTypeIdentity>();
        for (var current = type; current is not null; current = _baseTypes.Resolve(current))
        {
            var inherited = _baseTypes.Resolve(current) is { } baseType ? _interfaceMaps.Read(baseType).Length : 0;
            ordered.AddRange(_interfaceMaps.Read(current).AsSpan(inherited..));
        }
        return ordered;
    }
}
