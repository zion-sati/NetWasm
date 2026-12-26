// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata.TypeReach;

// Collects the type definitions that the entities added to it name. It decodes an instantiation with itself as the provider,
// so the types in its arguments are added as they are met.
internal sealed class NamedTypeCollector(
    ManagedAssembly assembly, ITypeDefinitionNameReader definitions, ITypeReferenceIdentityReader references)
    : ISignatureTypeProvider<ValueTuple, ValueTuple>
{
    private readonly ManagedAssembly _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
    private readonly ITypeDefinitionNameReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly ITypeReferenceIdentityReader _references = references ?? throw new ArgumentNullException(nameof(references));

    public HashSet<NamedType> Named { get; } = [];

    public void Add(EntityHandle entity)
    {
        var reader = _assembly.Reader;
        switch (entity.Kind)
        {
            case HandleKind.TypeDefinition:
                Named.Add(Read((TypeDefinitionHandle)entity));
                break;
            case HandleKind.TypeReference:
                Named.Add(Read((TypeReferenceHandle)entity));
                break;
            case HandleKind.TypeSpecification:
                reader.GetTypeSpecification((TypeSpecificationHandle)entity).DecodeSignature(this, default);
                break;
            case HandleKind.MethodDefinition:
                Add(reader.GetMethodDefinition((MethodDefinitionHandle)entity).GetDeclaringType());
                break;
            case HandleKind.FieldDefinition:
                Add(reader.GetFieldDefinition((FieldDefinitionHandle)entity).GetDeclaringType());
                break;
            case HandleKind.MemberReference:
                Add(reader.GetMemberReference((MemberReferenceHandle)entity).Parent);
                break;
            case HandleKind.MethodSpecification:
                var specification = reader.GetMethodSpecification((MethodSpecificationHandle)entity);
                Add(specification.Method);
                specification.DecodeSignature(this, default);
                break;
        }
    }

    public ValueTuple GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Note(handle);

    public ValueTuple GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => Note(handle);

    public ValueTuple GetTypeFromSpecification(MetadataReader reader, ValueTuple genericContext, TypeSpecificationHandle handle, byte rawTypeKind) => Note(handle);

    public ValueTuple GetArrayType(ValueTuple elementType, ArrayShape shape) => default;

    public ValueTuple GetByReferenceType(ValueTuple elementType) => default;

    public ValueTuple GetFunctionPointerType(MethodSignature<ValueTuple> signature) => default;

    public ValueTuple GetGenericInstantiation(ValueTuple genericType, ImmutableArray<ValueTuple> typeArguments) => default;

    public ValueTuple GetGenericMethodParameter(ValueTuple genericContext, int index) => default;

    public ValueTuple GetGenericTypeParameter(ValueTuple genericContext, int index) => default;

    public ValueTuple GetModifiedType(ValueTuple modifier, ValueTuple unmodifiedType, bool isRequired) => default;

    public ValueTuple GetPinnedType(ValueTuple elementType) => default;

    public ValueTuple GetPointerType(ValueTuple elementType) => default;

    public ValueTuple GetPrimitiveType(PrimitiveTypeCode typeCode) => default;

    public ValueTuple GetSZArrayType(ValueTuple elementType) => default;

    private ValueTuple Note(EntityHandle handle)
    {
        Add(handle);
        return default;
    }

    private NamedType Read(TypeDefinitionHandle type)
    {
        var (space, name) = _definitions.Read(_assembly.Reader, _assembly.Names, type);
        var fullName = space.Length == 0 ? name : $"{space}.{name}";
        return new(_assembly.Metadata.AssemblyIdentityAliases.Canonicalize(_assembly.Identity, fullName), fullName);
    }

    private NamedType Read(TypeReferenceHandle type)
    {
        var (named, fullName) = _references.Read(_assembly.Reader, type, _assembly.Identity);
        return new(_assembly.Metadata.AssemblyIdentityAliases.Canonicalize(named, fullName), fullName);
    }
}
