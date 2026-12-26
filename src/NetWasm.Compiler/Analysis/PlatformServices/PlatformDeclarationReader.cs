// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Reads the program's NetWasmPlatformAttribute from every assembly but CoreLib, so a host's package can declare its
// platform.
internal sealed class PlatformDeclarationReader(
    IAssemblyAttributeDescriptorReaderFactory attributes,
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver identities) : IPlatformDeclarationReader
{
    private const string AttributeName = "System.Runtime.InteropServices.WebAssembly.NetWasmPlatformAttribute";

    private readonly IAssemblyAttributeDescriptorReaderFactory _attributes = attributes ??
        throw new ArgumentNullException(nameof(attributes));
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolver _identities = identities ?? throw new ArgumentNullException(nameof(identities));

    public ImmutableArray<PlatformDeclaration> Read(MetadataCompilationSnapshot metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var coreLib = _types.FindType("System.Object", "the root of every type").Key.Assembly;
        var descriptors = _attributes.Create(metadata, _typeDefinitions, _identities);
        return
        [
            .. metadata.Assemblies
                .Where(assembly => assembly.Identity != coreLib)
                .SelectMany(assembly => descriptors.Read(assembly.Identity, AttributeName)
                    .Where(descriptor => _typeDefinitions.ResolveTypeIdentity(descriptor.AttributeType).FullName == AttributeName)
                    .Select(descriptor => new PlatformDeclaration(assembly.Identity, descriptor))),
        ];
    }
}
