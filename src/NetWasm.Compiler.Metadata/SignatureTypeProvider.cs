// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata;

// Maps an assembly's signatures to type identities.
internal sealed class SignatureTypeProvider : ISignatureTypeProvider<CliTypeIdentity, object?>
{
    private readonly AssemblyIdentity _sourceAssembly;
    private readonly MetadataReader? _owningReader;
    private readonly AssemblyIdentityAliases _assemblyIdentityAliases;
    private readonly bool _preserveCustomModifiers;
    private readonly DefinitionNames _names;
    private readonly ITypeDefinitionNameReader _definitions;
    private readonly ITypeReferenceIdentityReader _references;
    private readonly IEnumBaseChecker _enums;

    internal SignatureTypeProvider(
        AssemblyIdentity sourceAssembly,
        MetadataReader? owningReader,
        AssemblyIdentityAliases assemblyIdentityAliases,
        bool preserveCustomModifiers,
        DefinitionNames names,
        ITypeDefinitionNameReader definitions,
        ITypeReferenceIdentityReader references,
        IEnumBaseChecker enums)
    {
        _preserveCustomModifiers = preserveCustomModifiers;
        _assemblyIdentityAliases = assemblyIdentityAliases;
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
        _references = references ?? throw new ArgumentNullException(nameof(references));
        _enums = enums ?? throw new ArgumentNullException(nameof(enums));
        _sourceAssembly = sourceAssembly;
        _owningReader = owningReader;
    }

    public CliTypeIdentity GetArrayType(CliTypeIdentity elementType, ArrayShape shape) =>
        CliTypeIdentity.Array(elementType, shape.Rank);

    public CliTypeIdentity GetByReferenceType(CliTypeIdentity elementType) =>
        CliTypeIdentity.ManagedByReference(elementType);

    public CliTypeIdentity GetFunctionPointerType(MethodSignature<CliTypeIdentity> signature) =>
        CliTypeIdentity.FunctionPointer(new(
            signature.Header.RawValue,
            signature.GenericParameterCount,
            signature.RequiredParameterCount,
            new(signature.ReturnType, signature.ParameterTypes)));

    public CliTypeIdentity GetGenericInstantiation(
        CliTypeIdentity genericType,
        ImmutableArray<CliTypeIdentity> typeArguments) =>
        CliTypeIdentity.GenericInstantiation(genericType, typeArguments);

    public CliTypeIdentity GetGenericMethodParameter(object? genericContext, int index) =>
        TryGetArgument(genericContext, method: true, index) ??
        CliTypeIdentity.GenericParameter(method: true, index);

    public CliTypeIdentity GetGenericTypeParameter(object? genericContext, int index) =>
        TryGetArgument(genericContext, method: false, index) ??
        CliTypeIdentity.GenericParameter(method: false, index);

    public CliTypeIdentity GetModifiedType(
        CliTypeIdentity modifier,
        CliTypeIdentity unmodifiedType,
        bool isRequired) =>
        _preserveCustomModifiers ||
        modifier.FullName?.StartsWith("System.Runtime.CompilerServices.CallConv", StringComparison.Ordinal) == true
            ? CliTypeIdentity.Modified(unmodifiedType, modifier, isRequired)
            : unmodifiedType;

    public CliTypeIdentity GetPinnedType(CliTypeIdentity elementType) => elementType;

    public CliTypeIdentity GetPointerType(CliTypeIdentity elementType) =>
        CliTypeIdentity.UnmanagedPointer(elementType);

    public CliTypeIdentity GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
    {
        PrimitiveTypeCode.Void => Primitive("void", CliValueKind.Void),
        PrimitiveTypeCode.Boolean => Primitive("bool"),
        PrimitiveTypeCode.Char => Primitive("char"),
        PrimitiveTypeCode.SByte => Primitive("i1"),
        PrimitiveTypeCode.Byte => Primitive("u1"),
        PrimitiveTypeCode.Int16 => Primitive("i2"),
        PrimitiveTypeCode.UInt16 => Primitive("u2"),
        PrimitiveTypeCode.Int32 => Primitive("i4"),
        PrimitiveTypeCode.UInt32 => Primitive("u4"),
        PrimitiveTypeCode.Int64 => Primitive("i8", CliValueKind.I8),
        PrimitiveTypeCode.UInt64 => Primitive("u8", CliValueKind.I8),
        PrimitiveTypeCode.Single => Primitive("f4", CliValueKind.F4),
        PrimitiveTypeCode.Double => Primitive("f8", CliValueKind.F8),
        PrimitiveTypeCode.IntPtr => Primitive("nativeint", CliValueKind.NativeInt),
        PrimitiveTypeCode.UIntPtr => Primitive("nativeuint", CliValueKind.NativeInt),
        PrimitiveTypeCode.String => PrimitiveReference("string"),
        PrimitiveTypeCode.Object => PrimitiveReference("object"),
        PrimitiveTypeCode.TypedReference => Primitive(
            "typedref", CliValueKind.ValueType),
        _ => throw Unsupported($"primitive signature '{typeCode}'"),
    };

    public CliTypeIdentity GetSZArrayType(CliTypeIdentity elementType) =>
        CliTypeIdentity.SzArray(elementType);

    public CliTypeIdentity GetTypeFromDefinition(
        MetadataReader reader,
        TypeDefinitionHandle handle,
        byte rawTypeKind)
    {
        var definition = reader.GetTypeDefinition(handle);
        var (typeNamespace, typeName) = _definitions.Read(reader, _names, handle);
        // A nested type has no namespace of its own: its name is its outermost type's full name on.
        if (!definition.GetDeclaringType().IsNil)
            (typeNamespace, typeName) = ("", Qualify(typeNamespace, typeName));
        var identity = CliTypeIdentity.Named(
            _assemblyIdentityAliases.Canonicalize(_sourceAssembly, Qualify(typeNamespace, typeName)),
            typeNamespace,
            typeName,
            IsValueType(rawTypeKind));
        if (identity.Shape == CliTypeShape.Named &&
            _enums.Check(_owningReader ?? reader, (_owningReader ?? reader).GetTypeDefinition(handle).BaseType))
        {
            var storageType = definition.GetFields()
                .Select(reader.GetFieldDefinition)
                .Where(field => reader.GetString(field.Name) == "value__")
                .Select(field => field.DecodeSignature(this, genericContext: null))
                .Single();
            identity = identity.WithStackStorageType(storageType);
        }
        return identity;
    }

    public CliTypeIdentity GetTypeFromReference(
        MetadataReader reader,
        TypeReferenceHandle handle,
        byte rawTypeKind)
    {
        var (assembly, fullName) = _references.Read(reader, handle, _sourceAssembly);
        return CliTypeIdentity.Named(
            _assemblyIdentityAliases.Canonicalize(assembly, fullName),
            "",
            fullName,
            IsValueType(rawTypeKind));
    }

    public CliTypeIdentity GetTypeFromSpecification(
        MetadataReader reader,
        object? genericContext,
        TypeSpecificationHandle handle,
        byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

    private static CliTypeIdentity Primitive(
        string name,
        CliValueKind stackKind = CliValueKind.I4) =>
        CliTypeIdentity.Primitive(name, stackKind);

    private static CliTypeIdentity PrimitiveReference(string name) =>
        CliTypeIdentity.Primitive(name, CliValueKind.ManagedReference, isValueType: false);

    private static string Qualify(string typeNamespace, string typeName) =>
        string.IsNullOrEmpty(typeNamespace) ? typeName : $"{typeNamespace}.{typeName}";

    private static bool IsValueType(byte rawTypeKind) => rawTypeKind switch
    {
        0x11 => true,
        0x00 or 0x12 => false,
        _ => throw Unsupported($"named signature kind 0x{rawTypeKind:x2}"),
    };

    private static CliTypeIdentity? TryGetArgument(
        object? genericContext,
        bool method,
        int index)
    {
        if (genericContext is not CliGenericContext context)
        {
            return null;
        }
        context = context.Normalize();
        var arguments = method
            ? context.MethodArguments
            : context.TypeArguments;
        return (uint)index < (uint)arguments.Length ? arguments[index] : null;
    }

    private static CompilerException Unsupported(string shape) => new(
        new CompilerDiagnostic(
            DiagnosticCode.UnsupportedMetadata,
            $"unsupported {shape}"));
}
