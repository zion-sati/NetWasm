// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Analysis.TypeNames;

// Reads a type's names from the formatter that writes the type names file, so the text is what the program would have
// read from the file.
internal sealed class ClosedTypeNameReader(
    IRuntimeTypeNameFormatter names,
    ITypeDefinitionResolver definitions,
    IRuntimeTypeAssemblyResolver assemblies,
    IAssemblyIdentityFormatter assemblyNames) : IClosedTypeNameReader
{
    private static readonly IReadOnlyDictionary<CliTypeIdentity, string> NoGenericParameters =
        ImmutableDictionary<CliTypeIdentity, string>.Empty;

    private readonly IRuntimeTypeNameFormatter _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly ITypeDefinitionResolver _definitions = definitions ??
        throw new ArgumentNullException(nameof(definitions));
    private readonly IRuntimeTypeAssemblyResolver _assemblies = assemblies ??
        throw new ArgumentNullException(nameof(assemblies));
    private readonly IAssemblyIdentityFormatter _assemblyNames = assemblyNames ??
        throw new ArgumentNullException(nameof(assemblyNames));

    public string? Read(TypeNameKind kind, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        // The ID is the names file's key, which the text does not depend on.
        var symbol = _names.Format(0, type, _definitions, NoGenericParameters,
            argument => _assemblyNames.Format(_assemblies.Resolve(argument)));
        return kind switch
        {
            TypeNameKind.Name => symbol.Name,
            TypeNameKind.FullName => symbol.FullName,
            _ => symbol.DisplayName,
        };
    }
}
