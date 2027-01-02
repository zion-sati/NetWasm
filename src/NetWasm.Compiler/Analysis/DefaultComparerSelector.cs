// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IDefaultComparerSelector
{
    // The comparer EqualityComparer<T>.Default or Comparer<T>.Default holds, for a member of either on a closed T
    // (CreateDefaultComparer, get_Default); null for a member of another type or of an open T.
    DefaultComparer? Select(MethodInstanceModel member);
}

// A default comparer's class: its definition, its type and its type arguments.
internal sealed record DefaultComparer(
    TypeDefinitionModel Definition,
    CliTypeIdentity Type,
    ImmutableArray<CliTypeIdentity> Arguments);

// CreateDefaultComparer's choice, as CoreLib makes it: string's own equality comparer, a Nullable<T>'s over T, an
// enum's, the generic one where T implements IEquatable<T> or IComparable<T>, and the object one otherwise. The object is
// never null and its class is exactly the one chosen.
internal sealed class DefaultComparerSelector(
    ITypeDefinitionResolver typeDefinitions,
    ITypeFinder types,
    ISymbolFormatter symbols,
    ITypeRelationshipClassifier relationships,
    INullableTypeResolver nullableTypes) : IDefaultComparerSelector
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeRelationshipClassifier _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));

    public DefaultComparer? Select(MethodInstanceModel member)
    {
        ArgumentNullException.ThrowIfNull(member);
        if (member.DeclaringType is not { Shape: CliTypeShape.GenericInstantiation, TypeArguments: [var comparedType] } ||
            Choose(_symbols.Format(member.Definition.DeclaringType), comparedType) is not { } choice)
        {
            return null;
        }
        var definition = _types.FindType(choice.ComparerName, "EqualityComparer<T>.Default or Comparer<T>.Default");
        var type = choice.TypeArguments.IsEmpty
            ? CliTypeIdentity.FromDefinition(definition)
            : CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), choice.TypeArguments);
        return new(definition, type, choice.TypeArguments);
    }

    private Choice? Choose(string owner, CliTypeIdentity comparedType)
    {
        if (comparedType.ContainsGenericParameters)
        {
            return null;
        }

        var nullableType = _nullableTypes.Resolve(comparedType);
        var isEnum = IsEnum(comparedType);
        return owner switch
        {
            "System.Collections.Generic.EqualityComparer`1" when
                comparedType.CanonicalName == "primitive:string" =>
                NonGeneric("System.Collections.Generic.StringEqualityComparer"),
            "System.Collections.Generic.EqualityComparer`1" when nullableType is not null =>
                Generic("System.Collections.Generic.NullableEqualityComparer`1", nullableType),
            "System.Collections.Generic.EqualityComparer`1" when isEnum =>
                Generic("System.Collections.Generic.EnumEqualityComparer`1", comparedType),
            "System.Collections.Generic.EqualityComparer`1" when
                Implements(comparedType, "System.IEquatable`1") =>
                Generic("System.Collections.Generic.GenericEqualityComparer`1", comparedType),
            "System.Collections.Generic.EqualityComparer`1" =>
                Generic("System.Collections.Generic.ObjectEqualityComparer`1", comparedType),
            "System.Collections.Generic.Comparer`1" when nullableType is not null =>
                Generic("System.Collections.Generic.NullableComparer`1", nullableType),
            "System.Collections.Generic.Comparer`1" when isEnum =>
                Generic("System.Collections.Generic.EnumComparer`1", comparedType),
            "System.Collections.Generic.Comparer`1" when
                Implements(comparedType, "System.IComparable`1") =>
                Generic("System.Collections.Generic.GenericComparer`1", comparedType),
            "System.Collections.Generic.Comparer`1" =>
                Generic("System.Collections.Generic.ObjectComparer`1", comparedType),
            _ => null,
        };
    }

    private bool IsEnum(CliTypeIdentity type) =>
        type.IsValueType &&
        type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(type).IsEnum;

    private bool Implements(CliTypeIdentity comparedType, string interfaceName)
    {
        var interfaceDefinition = _types.FindType(interfaceName, "EqualityComparer<T>.Default or Comparer<T>.Default");
        var interfaceType = CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.FromDefinition(interfaceDefinition),
            [comparedType]);
        return _relationships.Classify(comparedType, interfaceType).IsAssignmentCompatible;
    }

    private static Choice NonGeneric(string comparerName) =>
        new(comparerName, []);

    private static Choice Generic(string comparerName, CliTypeIdentity argument) =>
        new(comparerName, [argument]);

    private sealed record Choice(
        string ComparerName,
        ImmutableArray<CliTypeIdentity> TypeArguments);
}
