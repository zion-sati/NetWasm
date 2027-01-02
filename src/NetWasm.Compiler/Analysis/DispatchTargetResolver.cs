// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class DispatchTargetResolver(
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods,
    IMethodImplementationResolver methodImplementations,
    IImplementedInterfaceResolver implementedInterfaces,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    ITypeRelationshipClassifier relationships,
    IBaseTypeResolver baseTypes,
    IMethodArgumentBinder arguments,
    IExplicitImplementationFinder explicitImplementations,
    IDefaultImplementationFinder defaultImplementations,
    IVariantDeclarationReader declarations,
    IInterfaceMapReader interfaceMaps) : IDispatchTargetResolver
{
    // The managed optimizer's devirtualization resolves through one resolver from every analysis worker at once.
    private readonly ConcurrentDictionary<(string Declaration, string Receiver), DispatchTargetModel?> _targets = new();

    public DispatchTargetModel? Resolve(
        MethodInstanceModel declaration,
        CliTypeIdentity receiver) =>
        _targets.GetOrAdd((declaration.CanonicalName, receiver.CanonicalName), _ => ResolveUncached(declaration, receiver));

    private DispatchTargetModel? ResolveUncached(
        MethodInstanceModel declaration,
        CliTypeIdentity receiver)
    {
        if (!relationships.Classify(receiver, declaration.DeclaringType).IsAssignmentCompatible)
        {
            return null;
        }

        var implementation = ResolveImplementation(receiver, declaration);
        return implementation is not null && !implementation.Definition.IsAbstract
            ? new DispatchTargetModel(receiver, implementation)
            : null;
    }

    private MethodInstanceModel? ResolveImplementation(
        CliTypeIdentity receiver,
        MethodInstanceModel declaration)
    {
        if (relationships.Classify(receiver, declaration.DeclaringType)
                .IsSzArrayGenericInterface &&
            ResolveArrayHelperName(declaration) is { } helperName)
        {
            var helperType = types.FindType(
                "System.Collections.Generic.SZArrayHelper", "an array used as a generic collection interface");
            var helper = helperType.Methods
                .Select(methods.GetMethod)
                .ContractMember(method => method.Name == helperName &&
                                  method.GenericArity == 1,
                    helperType.FullName, helperName, "of 1 type parameter(s)");
            return ResolveInstance(
                helper,
                [],
                [declaration.DeclaringType.TypeArguments[0]]);
        }
        return typeDefinitions.ResolveTypeIdentity(declaration.DeclaringType).IsInterface
            ? ResolveInterfaceImplementation(receiver, declaration)
            : ResolveOverride(receiver, declaration);
    }

    // ECMA-335 II.12.2: the most derived type with a MethodImpl for the interface
    // method, or that declares the interface and so maps the method to its own or
    // a base type's public virtual method of that name and signature, provides
    // the slot; a type that does not declare the interface keeps its base type's
    // mapping. The receiver runs that slot's override. As in CoreCLR, one type's
    // exact implementation comes before its variant ones, and both before its base
    // type's; with no class implementation the most specific default one runs.
    private MethodInstanceModel? ResolveInterfaceImplementation(
        CliTypeIdentity receiver,
        MethodInstanceModel declaration)
    {
        for (var current = receiver;
             current is not null;
             current = baseTypes.Resolve(current))
        {
            if (current.Shape is CliTypeShape.SzArray or CliTypeShape.Array)
            {
                continue;
            }
            foreach (var declared in declarations.Read(current, declaration))
            {
                if ((explicitImplementations.Find(current, declared, variant: false) ??
                     ImplicitImplementation(current, declared)) is { } slot)
                {
                    return ResolveOverride(receiver, slot);
                }
            }
        }
        return defaultImplementations.Find(receiver, declaration);
    }

    // A type that declares an interface its base type already has replaces the base's mapping only with a method of its own.
    private MethodInstanceModel? ImplicitImplementation(CliTypeIdentity type, MethodInstanceModel declared)
    {
        if (!implementedInterfaces.GetInterfaces(type).Contains(declared.DeclaringType))
        {
            return null;
        }
        if (PublicVirtualMethod(type, declared) is { } own)
        {
            return own;
        }
        var holder = baseTypes.Resolve(type);
        if (holder is not null && interfaceMaps.Read(holder).Contains(declared.DeclaringType))
        {
            return null;
        }
        for (; holder is not null; holder = baseTypes.Resolve(holder))
        {
            if (PublicVirtualMethod(holder, declared) is { } inherited)
            {
                return inherited;
            }
        }
        return null;
    }

    // The type's public virtual method with the interface method's name and its
    // signature as the declared interface gives it.
    private MethodInstanceModel? PublicVirtualMethod(
        CliTypeIdentity holder,
        MethodInstanceModel expected)
    {
        var definition = typeDefinitions.ResolveTypeIdentity(holder);
        var matching = VirtualMethods(holder, definition, expected.Definition.Name, expected.MethodArguments)
            .Where(method => method.Definition.IsPublic && SameSignature(method.Signature, expected.Signature))
            .ToArray();
        return matching.Length > 1
            ? DeclaredImplementation(matching, holder, definition, expected)
            : matching.SingleOrDefault();
    }

    // ECMA-335 II.10.3: from the slot's type down to the receiver, a virtual
    // method of the slot's name and signature replaces its body until a new slot
    // of that name and signature hides it. A MethodImpl replaces the body when it
    // names a method whose own slot this is, or, from a method that preserves
    // base overrides (a covariant override), any method that replaced it.
    private MethodInstanceModel ResolveOverride(CliTypeIdentity receiver, MethodInstanceModel slot)
    {
        var chain = new List<CliTypeIdentity>();
        var current = receiver;
        while (current is not null && !current.Equals(slot.DeclaringType))
        {
            chain.Add(current);
            current = baseTypes.Resolve(current);
        }
        if (current is null)
        {
            return slot;
        }
        var body = slot;
        var ownSlot = new HashSet<EntityKey> { slot.Definition.Key };
        var replacing = new HashSet<EntityKey> { slot.Definition.Key };
        var visible = true;
        for (var index = chain.Count - 1; index >= 0; index--)
        {
            var type = chain[index];
            if (type.Shape is CliTypeShape.SzArray or CliTypeShape.Array)
            {
                continue;
            }
            var replaced = methodImplementations.GetMethodImplementations(type).FirstOrDefault(mapping =>
                ownSlot.Contains(mapping.Declaration.Definition.Key) ||
                mapping.Body.Definition.PreservesBaseOverrides &&
                replacing.Contains(mapping.Declaration.Definition.Key));
            if (replaced is not null)
            {
                body = arguments.Bind(replaced.Body, slot.MethodArguments);
                replacing.Add(body.Definition.Key);
                if (!body.Definition.IsNewSlot)
                {
                    ownSlot.Add(body.Definition.Key);
                }
                continue;
            }
            if (!visible)
            {
                continue;
            }
            var definition = typeDefinitions.ResolveTypeIdentity(type);
            var matching = VirtualMethods(type, definition, slot.Definition.Name, slot.MethodArguments)
                .Where(method => SameSignature(method.Signature, slot.Signature))
                .ToArray();
            if ((matching.Length > 1 ? DeclaredOverride(matching, type, definition, slot) : matching.SingleOrDefault())
                is not { } same)
            {
                continue;
            }
            if (same.Definition.IsNewSlot)
            {
                visible = false;
                continue;
            }
            body = same;
            ownSlot.Add(same.Definition.Key);
            replacing.Add(same.Definition.Key);
        }
        return body;
    }

    // Overloads such as G<T>.M(T) and M(int) coincide once T is int. The method
    // that overrides the slot is the one whose declared signature is the slot's
    // as the type declares its base (ECMA-335 II.10.3.2). Only an instantiated
    // generic type's methods coincide, so the type is one.
    private MethodInstanceModel? DeclaredOverride(
        MethodInstanceModel[] matching,
        CliTypeIdentity type,
        TypeDefinitionModel definition,
        MethodInstanceModel slot)
    {
        var open = CliTypeIdentity.GenericInstantiation(
            type.ElementType!,
            [.. Enumerable.Range(0, definition.GenericArity)
                .Select(index => CliTypeIdentity.GenericParameter(method: false, index))]);
        var slotType = typeDefinitions.ResolveTypeIdentity(slot.DeclaringType).Key;
        var baseType = baseTypes.Resolve(open);
        while (baseType is not null && typeDefinitions.ResolveTypeIdentity(baseType).Key != slotType)
        {
            baseType = baseTypes.Resolve(baseType);
        }
        if (baseType is null)
        {
            return null;
        }
        var declared = slot.Definition.Signature.Substitute(
            baseType.Shape == CliTypeShape.GenericInstantiation ? baseType.TypeArguments : []);
        return matching.SingleOrDefault(method => SameSignature(method.Definition.Signature, declared));
    }

    private IEnumerable<MethodInstanceModel> VirtualMethods(
        CliTypeIdentity type,
        TypeDefinitionModel definition,
        string name,
        ImmutableArray<CliTypeIdentity> methodArguments) =>
        definition.Methods
            .Select(methods.GetMethod)
            .Where(method => method.Name == name &&
                             method.IsVirtual &&
                             !method.IsStatic &&
                             method.GenericArity == methodArguments.Length)
            .Select(method => InstanceFor(method, type, methodArguments));

    private string? ResolveArrayHelperName(MethodInstanceModel declaration)
    {
        var interfaceName = typeDefinitions.ResolveTypeIdentity(
            declaration.DeclaringType).FullName;
        return (interfaceName, declaration.Definition.Name) switch
        {
            ("System.Collections.Generic.IEnumerable`1", "GetEnumerator") =>
                "GetEnumerator",
            ("System.Collections.Generic.ICollection`1", "get_Count") or
            ("System.Collections.Generic.IReadOnlyCollection`1", "get_Count") =>
                "GetCount",
            ("System.Collections.Generic.ICollection`1", "get_IsReadOnly") =>
                "GetIsReadOnly",
            ("System.Collections.Generic.ICollection`1", "Add") => "Add",
            ("System.Collections.Generic.ICollection`1", "Clear") => "Clear",
            ("System.Collections.Generic.ICollection`1", "Contains") => "Contains",
            ("System.Collections.Generic.ICollection`1", "CopyTo") => "CopyTo",
            ("System.Collections.Generic.ICollection`1", "Remove") => "Remove",
            ("System.Collections.Generic.IList`1", "get_Item") or
            ("System.Collections.Generic.IReadOnlyList`1", "get_Item") =>
                "GetItem",
            ("System.Collections.Generic.IList`1", "set_Item") => "SetItem",
            ("System.Collections.Generic.IList`1", "IndexOf") => "IndexOf",
            ("System.Collections.Generic.IList`1", "Insert") => "Insert",
            ("System.Collections.Generic.IList`1", "RemoveAt") => "RemoveAt",
            _ => null,
        };
    }

    private MethodInstanceModel InstanceFor(
        MethodDefinitionModel definition,
        CliTypeIdentity declaringType,
        ImmutableArray<CliTypeIdentity> methodArguments) =>
        ResolveInstance(
            definition,
            declaringType.Shape == CliTypeShape.GenericInstantiation
                ? declaringType.TypeArguments
                : [],
            methodArguments);

    private MethodInstanceModel ResolveInstance(
        MethodDefinitionModel method,
        ImmutableArray<CliTypeIdentity> typeArguments,
        ImmutableArray<CliTypeIdentity> methodArguments) =>
        methodInstances.ResolveMethodInstance(
            method.Key.Assembly,
            method.Key.MetadataToken,
            symbols.Format(method),
            0,
            new CliGenericContext(typeArguments, methodArguments));

    // Overloads such as Box<T>.N(T) and N(int) coincide once T is int. The
    // implementation is the one whose declared signature matches the interface
    // method's, read through the interface as the type declares it, so N(T)
    // implements IShape<T>.N (ECMA-335 II.12.2). Only an instantiated generic
    // type's methods coincide, so the type is one.
    private MethodInstanceModel? DeclaredImplementation(
        MethodInstanceModel[] matching,
        CliTypeIdentity current,
        TypeDefinitionModel definition,
        MethodInstanceModel declaration)
    {
        var open = CliTypeIdentity.GenericInstantiation(
            current.ElementType!,
            [.. Enumerable.Range(0, definition.GenericArity)
                .Select(index => CliTypeIdentity.GenericParameter(method: false, index))]);
        var declared = implementedInterfaces.GetInterfaces(open)
            .Where(implemented => implemented.Substitute(current.TypeArguments).Equals(declaration.DeclaringType))
            .Select(implemented => declaration.Definition.Signature.Substitute(implemented.TypeArguments))
            .ToArray();
        return matching.SingleOrDefault(method =>
            declared.Any(signature => SameSignature(method.Definition.Signature, signature)));
    }

    private static bool SameSignature(
        MethodSignatureModel left,
        MethodSignatureModel right) =>
        left.ReturnSignatureType.Equals(right.ReturnSignatureType) &&
        left.ParameterSignatureTypes.SequenceEqual(right.ParameterSignatureTypes);
}
