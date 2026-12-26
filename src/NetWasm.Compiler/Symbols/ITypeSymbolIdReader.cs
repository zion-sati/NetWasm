// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Symbols;

internal interface ITypeSymbolIdReader
{
    // The types a type-symbols sidecar ISymbolSidecarWriter wrote has names of; none of an empty one.
    ImmutableHashSet<int> Read(ReadOnlySpan<byte> typeSymbols);
}
