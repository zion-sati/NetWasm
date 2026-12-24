// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

internal sealed class PlatformServiceBindingResolverFactory(
    IAssemblyAttributeDescriptorReaderFactory attributes,
    ICustomAttributeValueDecoderFactory values) : IPlatformServiceBindingResolverFactory
{
    private readonly IAssemblyAttributeDescriptorReaderFactory _attributes = attributes ??
        throw new ArgumentNullException(nameof(attributes));
    private readonly ICustomAttributeValueDecoderFactory _values = values ??
        throw new ArgumentNullException(nameof(values));

    public IPlatformServiceBindingResolver Create(
        ITypeFinder types,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver identities,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IBaseTypeResolver baseTypes) =>
        new PlatformServiceBindingResolver(
            new PlatformDeclarationReader(_attributes, types, typeDefinitions, identities),
            new PlatformDeclarationSelector(),
            new PlatformConstructorResolver(typeDefinitions, methods, methodInstances, symbols, baseTypes),
            _values,
            types,
            typeDefinitions,
            identities,
            methodInstances);
}
