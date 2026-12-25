// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

internal sealed class TypeDefinitionReader : ITypeDefinitionReader
{
    private readonly ITypeDefinitionNameReader _names;
    private readonly IEnumBaseChecker _enums;
    private readonly IValueTypeBaseChecker _valueTypes;
    private readonly IDelegateBaseChecker _delegates;
    private readonly IValueTypeDefinitionStackKindResolver _stackKinds;
    private readonly IEnumMemberReader _enumMembers;
    private readonly IInlineArrayLengthReader _inlineArrays;
    private readonly IAttributeFinder _attributes;

    public TypeDefinitionReader(
        ITypeDefinitionNameReader names,
        IEnumBaseChecker enums,
        IValueTypeBaseChecker valueTypes,
        IDelegateBaseChecker delegates,
        IValueTypeDefinitionStackKindResolver stackKinds,
        IEnumMemberReader enumMembers,
        IInlineArrayLengthReader inlineArrays,
        IAttributeFinder attributes)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _enums = enums ?? throw new ArgumentNullException(nameof(enums));
        _valueTypes = valueTypes ?? throw new ArgumentNullException(nameof(valueTypes));
        _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
        _stackKinds = stackKinds ?? throw new ArgumentNullException(nameof(stackKinds));
        _enumMembers = enumMembers ?? throw new ArgumentNullException(nameof(enumMembers));
        _inlineArrays = inlineArrays ?? throw new ArgumentNullException(nameof(inlineArrays));
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    }

    public TypeDefinitionModel Read(AssemblyDefinitionTables tables, TypeDefinitionHandle handle,
        ImmutableArray<FieldDefinitionModel> fields, ImmutableArray<EntityKey> methods)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var reader = tables.Reader;
        var definition = reader.GetTypeDefinition(handle);
        var key = new EntityKey(tables.Identity, tables.Tokens.Of(handle));
        var (typeNamespace, typeName) = _names.Read(reader, tables.Names, handle);
        var layout = definition.GetLayout();
        var isEnum = _enums.Check(reader, definition.BaseType);
        var enumUnderlyingType = isEnum
            ? fields.Single(field => field.Name == "value__").SignatureType
            : CliTypeIdentity.FromStackKind(_stackKinds.Resolve(typeName));
        var genericParameters = definition.GetGenericParameters().Select(reader.GetGenericParameter).ToArray();
        return new TypeDefinitionModel(
            key,
            typeNamespace,
            typeName,
            isEnum || typeName is not ("ValueType" or "Enum") && _valueTypes.Check(reader, definition.BaseType),
            [.. fields.Select(field => field.Key)],
            methods)
        {
            EnumMembers = isEnum ? _enumMembers.Read(fields, enumUnderlyingType) : [],
            LayoutKind = (definition.Attributes & TypeAttributes.LayoutMask) switch
            {
                TypeAttributes.SequentialLayout => CliTypeLayoutKind.Sequential,
                TypeAttributes.ExplicitLayout => CliTypeLayoutKind.Explicit,
                _ => CliTypeLayoutKind.Auto,
            },
            PackingSize = layout.PackingSize,
            DeclaredSize = layout.Size,
            InlineArrayLength = _inlineArrays.Read(reader, definition, key),
            GenericArity = genericParameters.Length,
            GenericParameterNames = [.. genericParameters.Select(parameter => reader.GetString(parameter.Name))],
            GenericParameterVariances = [.. genericParameters.Select(parameter => Variance(parameter.Attributes))],
            GenericParameterAttributes = [.. genericParameters.Select(parameter => (int)parameter.Attributes & 0x3F)],
            Attributes = (int)definition.Attributes,
            IsByRefLike = _attributes.Find(reader, definition.GetCustomAttributes(),
                "System.Runtime.CompilerServices.IsByRefLikeAttribute") is not null,
            IsInterface = (definition.Attributes & TypeAttributes.Interface) != 0,
            IsAbstract = (definition.Attributes & TypeAttributes.Abstract) != 0,
            IsSealed = (definition.Attributes & TypeAttributes.Sealed) != 0,
            IsBeforeFieldInit = (definition.Attributes & TypeAttributes.BeforeFieldInit) != 0,
            IsEnum = isEnum,
            IsDelegate = _delegates.Check(reader, definition.BaseType),
            EnumUnderlyingType = enumUnderlyingType,
            IsFlagsEnum = isEnum && _attributes.Find(reader, definition.GetCustomAttributes(), "System.FlagsAttribute") is not null,
            DeclaringType = definition.GetDeclaringType() is { IsNil: false } declaring
                ? new EntityKey(tables.Identity, tables.Tokens.Of(declaring))
                : null,
        };
    }

    private static CliGenericVariance Variance(GenericParameterAttributes attributes) =>
        (attributes & GenericParameterAttributes.VarianceMask) switch
        {
            GenericParameterAttributes.Covariant => CliGenericVariance.Covariant,
            GenericParameterAttributes.Contravariant => CliGenericVariance.Contravariant,
            _ => CliGenericVariance.Invariant,
        };
}
