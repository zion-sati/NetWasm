// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class AppendedTypeNamer(IRuntimeTypeNameFormatter names) : IAppendedTypeNamer
{
    private readonly IRuntimeTypeNameFormatter _names = names ?? throw new ArgumentNullException(nameof(names));

    public ImmutableArray<RuntimeTypeSymbol> Name(ImmutableArray<AddedType> types, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        return [.. types.Select(type => _names.Format(type.Layout.TypeId.Value, type.Identity, metadata.TypeDefinitions,
            ImmutableDictionary<CliTypeIdentity, string>.Empty,
            // Only a type argument's name says its assembly.
            static argument => throw new ArgumentException($"{argument} is a type argument.", nameof(argument))))];
    }
}
