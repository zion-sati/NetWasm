// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

internal sealed class MetadataTypeResolver(
    ITypeDefinitionResolver typeDefinitions) : IMetadataTypeResolver
{
    public TypeDefinitionModel Resolve(
        MetadataAssemblySnapshot source,
        EntityHandle handle)
    {
        if (handle.Kind == HandleKind.TypeDefinition)
        {
            var definition = source.Types[source.Tokens.Of(handle)];
            var canonicalAssembly = source.AssemblyIdentityAliases.Canonicalize(
                definition.Key.Assembly, definition.FullName);
            return canonicalAssembly == definition.Key.Assembly
                ? definition
                : typeDefinitions.ResolveTypeIdentity(CliTypeIdentity.Named(
                    canonicalAssembly, "", definition.FullName, definition.IsValueType));
        }
        var provider = SignatureTypeProviderFactory.Create(
            source.Identity,
            source.Reader,
            source.AssemblyIdentityAliases, names: source.Names);
        var identity = handle.Kind switch
        {
            HandleKind.TypeReference => provider.GetTypeFromReference(
                source.Reader,
                (TypeReferenceHandle)handle,
                rawTypeKind: 0x12),
            HandleKind.TypeSpecification => provider.GetTypeFromSpecification(
                source.Reader,
                genericContext: null,
                (TypeSpecificationHandle)handle,
                rawTypeKind: 0x12),
            _ => throw new CompilerException(
                new CompilerDiagnostic(
                    DiagnosticCode.UnsupportedMetadata,
                    $"unsupported type reference shape '{handle.Kind}'")),
        };
        return typeDefinitions.ResolveTypeIdentity(identity);
    }
}
