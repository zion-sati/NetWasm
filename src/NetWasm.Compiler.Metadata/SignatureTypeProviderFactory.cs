// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TypeNames;

namespace NetWasm.Compiler.Metadata;

// Composes the provider that decodes an assembly's signatures.
internal static class SignatureTypeProviderFactory
{
    internal static SignatureTypeProvider Create(AssemblyIdentity sourceAssembly, MetadataReader? owningReader = null,
        AssemblyIdentityAliases? assemblyIdentityAliases = null, bool preserveCustomModifiers = false, DefinitionNames? names = null) =>
        new(sourceAssembly, owningReader, assemblyIdentityAliases ?? AssemblyIdentityAliases.Empty, preserveCustomModifiers,
            names ?? DefinitionNames.Image, new TypeDefinitionNameReader(), new TypeReferenceIdentityReader(), new EnumBaseChecker());
}
