// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Symbols;

internal interface ITypeSymbolSidecarExtender
{
    // A type-symbols sidecar ISymbolSidecarWriter wrote, for the same build, with the names of more types.
    byte[] Extend(byte[] typeSymbols, ImmutableArray<RuntimeTypeSymbol> types);
}
