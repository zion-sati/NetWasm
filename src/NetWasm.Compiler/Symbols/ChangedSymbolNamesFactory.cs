// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Symbols;

internal sealed class ChangedSymbolNamesFactory : IChangedSymbolNamesFactory
{
    public IChangedSymbolNames Create(byte[] methodSymbols, int? nextId)
    {
        ArgumentNullException.ThrowIfNull(methodSymbols);
        return new SidecarSymbolNames(new(methodSymbols), nextId);
    }
}
