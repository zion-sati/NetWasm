// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Symbols;

internal sealed class TypeSymbolSidecarExtender(ISymbolSidecarWriter sidecars) : ITypeSymbolSidecarExtender
{
    private readonly ISymbolSidecarWriter _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));

    public byte[] Extend(byte[] typeSymbols, ImmutableArray<RuntimeTypeSymbol> types)
    {
        ArgumentNullException.ThrowIfNull(typeSymbols);
        var view = new SymbolSidecarView(typeSymbols);
        return _sidecars.Write(SymbolSidecarKind.Type, view.BuildId,
        [
            .. Enumerable.Range(0, view.Count).Select(entry => new SymbolSidecarEntry(view.Id(entry), view.Strings(entry))),
            .. types.Select(static type => new SymbolSidecarEntry(type.TypeId, [type.Name, type.Namespace, type.FullName, type.DisplayName])),
        ]).Bytes;
    }
}
