// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Symbols;

internal interface ITypeSymbolReader
{
    // The entries of a type-symbols sidecar ISymbolSidecarWriter wrote, in ID order.
    ImmutableArray<SymbolSidecarEntry> Read(byte[] typeSymbols);
}
