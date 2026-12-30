// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeNamer(IRuntimeTypeNameFormatter names, IAssemblyIdentityFormatterFactory assemblyNames, IRuntimeTypeAssemblyResolverFactory assemblies)
    : IAppendedTypeNamer
{
    private readonly IRuntimeTypeNameFormatter _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly IAssemblyIdentityFormatterFactory _assemblyNames = assemblyNames ?? throw new ArgumentNullException(nameof(assemblyNames));
    private readonly IRuntimeTypeAssemblyResolverFactory _assemblies = assemblies ?? throw new ArgumentNullException(nameof(assemblies));

    public ImmutableArray<RuntimeTypeSymbol> Name(ImmutableArray<AddedType> types, MetadataCompilationSnapshot snapshot, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(metadata);
        var (assemblies, names) = (_assemblies.Create(metadata.TypeDefinitions), _assemblyNames.Create(snapshot.Assemblies));
        return [.. types.Select(type => _names.Format(type.Layout.TypeId.Value, type.Identity, metadata.TypeDefinitions,
            ImmutableDictionary<CliTypeIdentity, string>.Empty, argument => names.Format(assemblies.Resolve(argument))))];
    }
}
