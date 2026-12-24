// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.MethodLookups;

internal sealed class DeclaredMethodResolver(
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IDeclaredMethodResolver
{
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel Resolve(CliTypeIdentity type, MethodDefinitionModel definition)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(definition);
        return _methodInstances.ResolveMethodInstance(
            definition.Key.Assembly,
            definition.Key.MetadataToken,
            _symbols.Format(definition),
            0,
            new CliGenericContext(type.Shape == CliTypeShape.GenericInstantiation ? type.TypeArguments : [], []));
    }
}
