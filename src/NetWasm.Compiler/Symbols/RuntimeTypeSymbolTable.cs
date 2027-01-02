// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Symbols;

// Every runtime type's names, ordered by type ID; the exception types among them, which every build's
// type-symbols file names for crash reports; and the digest of all of them, which goes into the build ID.
public sealed record RuntimeTypeSymbolTable(
    ImmutableArray<RuntimeTypeSymbol> Symbols,
    ImmutableHashSet<int> ExceptionTypeIds,
    ImmutableArray<byte> Digest)
{
    // The types whose names the program can never read. A type-symbols file names one only where it is an exception type.
    public ImmutableHashSet<int> UnnamedTypeIds { get; init; } = [];
}
