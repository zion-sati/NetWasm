// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The types whose Type object a program can make. One exists for a typeof, a type handle, an exact GetType() and a
// member descriptor's type (the program's TypeObjects, which leave out the types it only names, as a type test does), and
// for any object the program allocates or creates uninitialized, which GetType() answers. From those, a type fact read
// makes more: the base type (any read takes it), and the generic arguments, declaring types, generic definitions, element
// types, interfaces and Nullable<T>'s T the program's reads ask for, as the type facts closure plans them. An array's
// element type id makes its element's Type (Array.InternalElementType, which a shared array's GetType reads), and
// structure marshalling creates its structures' array fields from their element's Type, so every element of the
// program's array types can be made. A scan of the type table (Type.GetType by name, MakeGenericType, GetNestedTypes,
// Assembly.GetTypes) can make any registered type's, so a program that reaches one can make every type's; a lookup of an
// instantiation of a definition the program names can make that definition's, with what their facts name. Arrays, pointers
// and by-references are left out: a shared array's GetType and MakeArrayType make those from their element.
internal sealed class TypeObjectProducibilityAnalyzer(
    IRuntimeTypeFactsClosurePlanner typeFacts,
    ITypeTableScanReader scans,
    IConstructionFactsReader constructions) : ITypeObjectProducibilityAnalyzer
{
    private readonly ITypeTableScanReader _scans = scans ?? throw new ArgumentNullException(nameof(scans));
    private readonly IConstructionFactsReader _constructions = constructions ?? throw new ArgumentNullException(nameof(constructions));
    private readonly IRuntimeTypeFactsClosurePlanner _typeFacts = typeFacts ?? throw new ArgumentNullException(nameof(typeFacts));

    public ProducibleTypeObjects? Producible(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (_scans.Read(program) is not { } lookedUp) return null;
        var constructed = lookedUp.Select(_constructions.Read).ToArray();
        var seeds = new HashSet<CliTypeIdentity>(program.TypeObjects);
        seeds.UnionWith(program.AllocatedTypes);
        seeds.UnionWith(program.UninitializedObjectTypes);
        seeds.UnionWith(program.StructMarshallingTypes);
        foreach (var facts in constructed) seeds.UnionWith(facts.Types);
        foreach (var type in program.TypeObjects.Concat(program.AllocatedTypes).Concat(program.ConstructedTypes))
        {
            if (type.Shape is CliTypeShape.SzArray or CliTypeShape.Array && type.ElementType is { } element) seeds.Add(element);
        }
        var planned = _typeFacts.Plan([.. seeds], new RuntimeTypeFactReads(
            GenericArguments: program.RequiresGenericArguments,
            DeclaringTypes: program.RequiresDeclaringTypes,
            GenericDefinitions: program.RequiresGenericDefinitions,
            ElementTypes: program.RequiresElementTypes,
            Interfaces: program.RequiresInterfaces,
            NullableUnderlyingTypes: program.RequiresNullableUnderlyingTypes));
        return new([.. seeds.Concat(planned).Select(static type => type.CanonicalName)],
            constructed.SelectMany(static facts => facts.Definitions));
    }
}
