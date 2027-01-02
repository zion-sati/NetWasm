// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// Names a signature's types as C# writes them. Regex's pattern methods take and return few kinds of type; any other gets a
// name C# has no type for, so its method matches no known shape.
internal sealed class CSharpTypeNameProvider : ISignatureTypeProvider<string, object?>
{
    private const string Unnamed = "?";

    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
    {
        PrimitiveTypeCode.Void => "void",
        PrimitiveTypeCode.Boolean => "bool",
        PrimitiveTypeCode.Char => "char",
        PrimitiveTypeCode.Int32 => "int",
        PrimitiveTypeCode.String => "string",
        _ => Unnamed,
    };

    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var type = reader.GetTypeReference(handle);
        var name = reader.GetString(type.Name).Split('`')[0];
        return type.ResolutionScope.Kind == HandleKind.TypeReference
            ? $"{GetTypeFromReference(reader, (TypeReferenceHandle)type.ResolutionScope, rawTypeKind)}.{name}"
            : $"global::{reader.GetString(type.Namespace)}.{name}";
    }

    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
        $"{genericType}<{string.Join(", ", typeArguments)}>";

    public string GetSZArrayType(string elementType) => elementType + "[]";

    public string GetArrayType(string elementType, ArrayShape shape) => Unnamed;

    public string GetByReferenceType(string elementType) => Unnamed;

    public string GetFunctionPointerType(MethodSignature<string> signature) => Unnamed;

    public string GetGenericMethodParameter(object? genericContext, int index) => Unnamed;

    public string GetGenericTypeParameter(object? genericContext, int index) => Unnamed;

    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => Unnamed;

    public string GetPinnedType(string elementType) => Unnamed;

    public string GetPointerType(string elementType) => Unnamed;

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Unnamed;

    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
        Unnamed;
}
