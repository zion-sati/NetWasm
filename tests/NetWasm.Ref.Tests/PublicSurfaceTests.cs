// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Ref.Tests;

// An app compiles against CoreLib's public members, so one that .NET lacks can take a call that .NET gives to something else: an instance
// method wins over the app's own extension method of that name. PublicSurface.txt lists the ones that are there on purpose, or that .NET has
// too without naming them in its reference assemblies.
public sealed class PublicSurfaceTests
{
    [Fact]
    public void CoreLibShowsNothingMoreThanDotNet()
    {
        var framework = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Metadata("FrameworkReferenceAssemblies"), "*.dll"))
        {
            foreach (var (type, members) in Surface(path))
            {
                if (!framework.TryGetValue(type, out var known)) framework[type] = known = new(StringComparer.Ordinal);
                known.UnionWith(members);
            }
        }
        Assert.True(framework.Count > 3000);

        var extra = Surface(CoreLibReference())
            .Where(static pair => !pair.Key.StartsWith("NetWasm.", StringComparison.Ordinal) &&
                !pair.Key.StartsWith("System.Runtime.InteropServices.WebAssembly.", StringComparison.Ordinal))
            .SelectMany(pair => framework.TryGetValue(pair.Key, out var known)
                ? pair.Value.Except(known).Select(member => $"{pair.Key} :: {member}")
                : [pair.Key])
            .Order(StringComparer.Ordinal);

        Assert.Equal(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "PublicSurface.txt"))
            .Where(static line => line.Length != 0 && line[0] != '#').Order(StringComparer.Ordinal), extra);
    }

    private static string Metadata(string key) => typeof(PublicSurfaceTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value!;

    private static string CoreLibReference() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        $"../../../../../src/NetWasm.CoreLib/bin/{typeof(PublicSurfaceTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration}/net10.0/ref/NetWasm.CoreLib.dll"));

    // The public and protected methods and fields of each type that other assemblies can name.
    private static Dictionary<string, HashSet<string>> Surface(string path)
    {
        using var file = new PEReader(File.OpenRead(path));
        var surface = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        if (!file.HasMetadata) return surface;
        var metadata = file.GetMetadataReader();
        var names = new SignatureNames();
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            // The compiler's own names, as of an extension block, begin with '<'.
            if (!IsVisible(metadata, type) || metadata.GetString(type.Name).StartsWith('<')) continue;
            var members = surface[SignatureNames.Name(metadata, handle)] = new(StringComparer.Ordinal);
            foreach (var method in type.GetMethods().Select(metadata.GetMethodDefinition))
            {
                if ((method.Attributes & MethodAttributes.MemberAccessMask) is not (MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem)) continue;
                var signature = method.DecodeSignature(names, null);
                members.Add($"{(method.Attributes.HasFlag(MethodAttributes.Static) ? "static " : "")}{metadata.GetString(method.Name)}" +
                    $"{(signature.GenericParameterCount == 0 ? "" : $"`{signature.GenericParameterCount}")}({string.Join(",", signature.ParameterTypes)}):{signature.ReturnType}");
            }
            foreach (var field in type.GetFields().Select(metadata.GetFieldDefinition))
            {
                if ((field.Attributes & FieldAttributes.FieldAccessMask) is FieldAttributes.Public or FieldAttributes.Family or FieldAttributes.FamORAssem)
                    members.Add($"field {metadata.GetString(field.Name)}");
            }
        }
        return surface;
    }

    private static bool IsVisible(MetadataReader metadata, TypeDefinition type) => (type.Attributes & TypeAttributes.VisibilityMask) switch
    {
        TypeAttributes.Public => true,
        TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem =>
            IsVisible(metadata, metadata.GetTypeDefinition(type.GetDeclaringType())),
        _ => false,
    };

    private sealed class SignatureNames : ISignatureTypeProvider<string, object?>
    {
        public static string Name(MetadataReader metadata, TypeDefinitionHandle handle)
        {
            var type = metadata.GetTypeDefinition(handle);
            var name = metadata.GetString(type.Name);
            return type.GetDeclaringType() is { IsNil: false } outer ? $"{Name(metadata, outer)}+{name}" : $"{metadata.GetString(type.Namespace)}.{name}";
        }

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => Name(reader, handle);
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeReference(handle);
            var name = reader.GetString(type.Name);
            return type.ResolutionScope.Kind == HandleKind.TypeReference
                ? $"{GetTypeFromReference(reader, (TypeReferenceHandle)type.ResolutionScope, rawTypeKind)}+{name}"
                : $"{reader.GetString(type.Namespace)}.{name}";
        }

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => $"System.{typeCode}";
        public string GetSZArrayType(string elementType) => $"{elementType}[]";
        public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{shape.Rank}]";
        public string GetPointerType(string elementType) => $"{elementType}*";
        public string GetByReferenceType(string elementType) => $"{elementType}&";
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => $"{genericType}<{string.Join(",", typeArguments)}>";
        public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";
        public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";
        public string GetFunctionPointerType(MethodSignature<string> signature) => $"delegate*<{string.Join(",", signature.ParameterTypes)},{signature.ReturnType}>";
        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
    }
}
