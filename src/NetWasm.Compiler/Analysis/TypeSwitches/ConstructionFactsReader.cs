// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The generic definitions whose instantiations, and the other types, that Type objects can be made of once a program holds an
// unknown instantiation of a definition: the definition itself, and what its type facts name.
internal sealed record ConstructionFacts(ImmutableArray<CliTypeIdentity> Definitions, ImmutableArray<CliTypeIdentity> Types);

internal interface IConstructionFactsReader
{
    ConstructionFacts Read(CliTypeIdentity definition);
}

// Reads the definition over its own type parameters: its base type, its interfaces and its declaring type, with the element
// and argument types in them. A type parameter stands for an argument of the instantiation, which the lookup is given as a
// Type object, so that one is made already. An instantiation in a fact counts as any instantiation of its definition, which
// is read in turn, once, so a definition whose base type holds ever larger instantiations of itself ends too. The facts of a
// type that is no instantiation are planned where it is seen (RuntimeTypeFactsClosurePlanner).
internal sealed class ConstructionFactsReader(
    IBaseTypeResolver bases,
    IImplementedInterfaceResolver interfaces,
    ITypeDefinitionResolver definitions,
    ITypeIdentityResolver identities) : IConstructionFactsReader
{
    private readonly IBaseTypeResolver _bases = bases ?? throw new ArgumentNullException(nameof(bases));
    private readonly IImplementedInterfaceResolver _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeIdentityResolver _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ConstructionFacts Read(CliTypeIdentity definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var met = new List<CliTypeIdentity> { definition };
        var types = new List<CliTypeIdentity>();
        var seen = new HashSet<CliTypeIdentity> { definition };
        for (var next = 0; next < met.Count; next++)
        {
            var model = _definitions.ResolveTypeIdentity(met[next]);
            var instantiation = CliTypeIdentity.GenericInstantiation(met[next],
                [.. Enumerable.Range(0, model.GenericArity).Select(static index => CliTypeIdentity.GenericParameter(method: false, index))]);
            if (_bases.Resolve(instantiation) is { } baseType) Meet(baseType);
            foreach (var declared in _interfaces.GetInterfaces(instantiation)) Meet(declared);
            if (model.DeclaringType is { } declaring) Meet(_identities.GetTypeIdentity(declaring));
        }
        return new([.. met], [.. types]);

        void Meet(CliTypeIdentity type)
        {
            if (type.Shape == CliTypeShape.GenericInstantiation)
            {
                if (seen.Add(type.ElementType!)) met.Add(type.ElementType!);
                foreach (var argument in type.TypeArguments) Meet(argument);
            }
            else if (type.ElementType is { } element)
            {
                Meet(element);
            }
            else if (!type.ContainsGenericParameters && seen.Add(type))
            {
                types.Add(type);
            }
        }
    }
}
