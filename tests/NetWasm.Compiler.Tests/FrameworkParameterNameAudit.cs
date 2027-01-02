// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Tests;

// The public and protected methods whose parameters have other names than in .NET's reference assemblies: a named
// argument would not compile, and an ArgumentException names the wrong parameter. One row per method, sorted.
internal static class FrameworkParameterNameAudit
{
    public static IReadOnlyList<string> Compute(IEnumerable<string> netWasm, IEnumerable<string> upstream)
    {
        var ours = Read(netWasm);
        var theirs = Read(upstream);
        return
        [
            .. ours.Where(method => theirs.TryGetValue(method.Key, out var names) && names != method.Value)
                .Select(method => $"{method.Key}\t({method.Value}) upstream ({theirs[method.Key]})")
                .Order(StringComparer.Ordinal),
        ];
    }

    // Each method's parameter names under its declaring type, name and signature.
    private static Dictionary<string, string> Read(IEnumerable<string> assemblies)
    {
        var methods = new Dictionary<string, string>(StringComparer.Ordinal);
        var types = new TypeNames();
        foreach (var path in assemblies)
        {
            using var file = new PEReader(File.OpenRead(path));
            if (!file.HasMetadata)
            {
                continue;
            }
            var reader = file.GetMetadataReader();
            foreach (var handle in reader.TypeDefinitions.Where(handle => IsVisible(reader, handle)))
            {
                var type = types.GetTypeFromDefinition(reader, handle, 0);
                foreach (var method in reader.GetTypeDefinition(handle).GetMethods().Select(reader.GetMethodDefinition))
                {
                    if ((method.Attributes & MethodAttributes.MemberAccessMask) is not
                        (MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem))
                    {
                        continue;
                    }
                    var signature = method.DecodeSignature(types, null);
                    var names = new string[signature.ParameterTypes.Length];
                    foreach (var parameter in method.GetParameters().Select(reader.GetParameter))
                    {
                        if (parameter.SequenceNumber > 0)
                        {
                            names[parameter.SequenceNumber - 1] = reader.GetString(parameter.Name);
                        }
                    }
                    var arity = signature.GenericParameterCount == 0 ? "" : "`" + signature.GenericParameterCount;
                    methods[$"{type}.{reader.GetString(method.Name)}{arity}({string.Join(", ", signature.ParameterTypes)}) : {signature.ReturnType}"] =
                        string.Join(", ", names);
                }
            }
        }
        return methods;
    }

    private static bool IsVisible(MetadataReader reader, TypeDefinitionHandle handle)
    {
        while (true)
        {
            var type = reader.GetTypeDefinition(handle);
            var visibility = type.Attributes & TypeAttributes.VisibilityMask;
            if (visibility == TypeAttributes.Public)
            {
                return true;
            }
            if (visibility is not (TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem))
            {
                return false;
            }
            handle = type.GetDeclaringType();
        }
    }

    private sealed class TypeNames : ISignatureTypeProvider<string, object?>
    {
        public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{new string(',', shape.Rank - 1)}]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetFunctionPointerType(MethodSignature<string> signature) =>
            $"{signature.ReturnType} *({string.Join(", ", signature.ParameterTypes)})";
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
            $"{genericType}<{string.Join(", ", typeArguments)}>";
        public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;
        public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetPinnedType(string elementType) => elementType;
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => "System." + typeCode;
        public string GetSZArrayType(string elementType) => elementType + "[]";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeDefinition(handle);
            var declaring = type.GetDeclaringType();
            return declaring.IsNil
                ? Join(reader.GetString(type.Namespace), reader.GetString(type.Name))
                : $"{GetTypeFromDefinition(reader, declaring, rawTypeKind)}+{reader.GetString(type.Name)}";
        }

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeReference(handle);
            return type.ResolutionScope.Kind == HandleKind.TypeReference
                ? $"{GetTypeFromReference(reader, (TypeReferenceHandle)type.ResolutionScope, rawTypeKind)}+{reader.GetString(type.Name)}"
                : Join(reader.GetString(type.Namespace), reader.GetString(type.Name));
        }

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

        private static string Join(string space, string name) => space.Length == 0 ? name : $"{space}.{name}";
    }
}
