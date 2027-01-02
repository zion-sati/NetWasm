// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;

namespace NetWasm.FastEdits.Outlines;

/// <summary>Names the types of a signature. A type of another assembly has that assembly's name too, since two may have one of the same name.</summary>
internal sealed class SignatureNames : ISignatureTypeProvider<string, object?>
{
    public string GetArrayType(string elementType, ArrayShape shape) =>
        $"{elementType}[{shape.Rank}|{string.Join(',', shape.Sizes)}|{string.Join(',', shape.LowerBounds)}]";

    public string GetByReferenceType(string elementType) => elementType + "&";

    public string GetFunctionPointerType(MethodSignature<string> signature) => "function " + Name(signature);

    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => $"{genericType}<{string.Join(',', typeArguments)}>";

    public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;

    public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;

    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => $"{unmodifiedType} {(isRequired ? "modreq" : "modopt")}({modifier})";

    public string GetPinnedType(string elementType) => elementType + " pinned";

    public string GetPointerType(string elementType) => elementType + "*";

    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

    public string GetSZArrayType(string elementType) => elementType + "[]";

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeDefinition(handle);
        var outer = type.GetDeclaringType();
        return Kind(rawTypeKind) + (outer.IsNil ? Name(reader, type.Namespace, type.Name) : $"{GetTypeFromDefinition(reader, outer, 0)}+{reader.GetString(type.Name)}");
    }

    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        var type = reader.GetTypeReference(handle);
        var name = Name(reader, type.Namespace, type.Name);
        return Kind(rawTypeKind) + type.ResolutionScope.Kind switch
        {
            HandleKind.TypeReference => $"{GetTypeFromReference(reader, (TypeReferenceHandle)type.ResolutionScope, 0)}+{name}",
            HandleKind.AssemblyReference => $"[{reader.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).GetAssemblyName().FullName}]{name}",
            _ => $"[{type.ResolutionScope.Kind}]{name}",
        };
    }

    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
        reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

    // A signature says of each type whether it is a class or a struct. Elsewhere nothing does.
    private static string Kind(byte rawTypeKind) => rawTypeKind == 0 ? "" : (SignatureTypeKind)rawTypeKind + " ";

    // Convention, parameters and result, as they follow a method's name.
    public static string Name(MethodSignature<string> signature) =>
        $"`{signature.GenericParameterCount}({signature.Header} {signature.RequiredParameterCount}|{string.Join(',', signature.ParameterTypes)}){signature.ReturnType}";

    private static string Name(MetadataReader reader, StringHandle space, StringHandle name) =>
        space.IsNil ? reader.GetString(name) : $"{reader.GetString(space)}.{reader.GetString(name)}";
}
