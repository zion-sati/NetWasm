// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

internal sealed class ProgramMetadataServicesFactory(
    ITypeRepositoryFactory types,
    IFieldRepositoryFactory fields,
    IMethodRepositoryFactory methods,
    ISymbolFormatterFactory symbols,
    ITypeClassifierFactory typeClassifiers,
    ITypeDefinitionResolverFactory typeDefinitions,
    IRuntimeIntrinsicRegistryFactory intrinsics) : IProgramMetadataServicesFactory
{
    private readonly ITypeRepositoryFactory _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepositoryFactory _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISymbolFormatterFactory _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeClassifierFactory _typeClassifiers = typeClassifiers ?? throw new ArgumentNullException(nameof(typeClassifiers));
    private readonly ITypeDefinitionResolverFactory _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IRuntimeIntrinsicRegistryFactory _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ProgramMetadataServices Create(MetadataCompilationSnapshot metadata, bool relaxedSimd)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        var symbols = _symbols.Create(metadata);
        return new(_types.Create(metadata), _fields.Create(metadata), _methods.Create(metadata), symbols,
            _typeClassifiers.Create(metadata), _typeDefinitions.Create(metadata),
            new(() => _intrinsics.Create(symbols, metadata.Methods, relaxedSimd)))
        { RemainingTypes = metadata.RemainingTypes };
    }
}
