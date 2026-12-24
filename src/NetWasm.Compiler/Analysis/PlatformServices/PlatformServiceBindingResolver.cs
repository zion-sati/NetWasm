// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Resolves the platform the program declares to its parameterless constructor and its description (DeclaredPlatform).
internal sealed class PlatformServiceBindingResolver(
    IPlatformDeclarationReader declarations,
    IPlatformDeclarationSelector selector,
    IPlatformConstructorResolver constructors,
    ICustomAttributeValueDecoderFactory values,
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver identities,
    IMethodInstanceResolver methodInstances) : IPlatformServiceBindingResolver
{
    private readonly IPlatformDeclarationReader _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
    private readonly IPlatformDeclarationSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly IPlatformConstructorResolver _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly ICustomAttributeValueDecoderFactory _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolver _identities = identities ?? throw new ArgumentNullException(nameof(identities));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));

    public DeclaredPlatform? Resolve(MetadataCompilationSnapshot metadata, bool wasi)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var declarations = _declarations.Read(metadata);
        if (declarations.IsEmpty)
        {
            return null;
        }

        var (assembly, attribute) = _selector.Select(declarations, metadata.EntryAssemblyIdentity);
        var decoder = _values.Create(
            metadata, _typeDefinitions, _identities, _methodInstances, _types.FindType("System.Type", "a [NetWasmPlatform] attribute").Key);
        if (decoder.Decode(attribute).FixedArguments is not [{ Value: CliTypeIdentity platform }])
        {
            throw InvalidPlatform.Because($"the NetWasmPlatformAttribute in '{assembly.Name}' must name a platform type");
        }

        return new DeclaredPlatform(
            _constructors.Resolve(platform, wasi),
            $"'{_typeDefinitions.ResolveTypeIdentity(platform).FullName}', declared in {assembly.Name}");
    }
}
