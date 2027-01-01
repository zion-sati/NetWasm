// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Symbols;

internal sealed class TypeSymbolSidecarExtender(ITypeSymbolReader reader, ISymbolSidecarWriter sidecars) : ITypeSymbolSidecarExtender
{
    private readonly ITypeSymbolReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly ISymbolSidecarWriter _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));

    public byte[] Extend(byte[] typeSymbols, ImmutableArray<RuntimeTypeSymbol> types)
    {
        ArgumentNullException.ThrowIfNull(typeSymbols);
        return _sidecars.Write(SymbolSidecarKind.Type, new SymbolSidecarView(typeSymbols).BuildId,
        [
            .. _reader.Read(typeSymbols),
            .. types.Select(static type => new SymbolSidecarEntry(type.TypeId, [type.Name, type.Namespace, type.FullName, type.DisplayName])),
        ]).Bytes;
    }
}
