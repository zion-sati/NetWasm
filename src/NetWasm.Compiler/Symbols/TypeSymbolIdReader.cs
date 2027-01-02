// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Symbols;

internal sealed class TypeSymbolIdReader : ITypeSymbolIdReader
{
    // An ID and four strings, each an offset and a length.
    private const int EntrySize = sizeof(int) * 9;

    public ImmutableHashSet<int> Read(ReadOnlySpan<byte> typeSymbols)
    {
        var ids = ImmutableHashSet.CreateBuilder<int>();
        if (typeSymbols.IsEmpty) return ids.ToImmutable();
        var count = BinaryPrimitives.ReadInt32LittleEndian(typeSymbols[(SymbolSidecarWriter.HeaderSize - sizeof(int) * 2)..]);
        // Each entry has the step from the ID before.
        var id = 0;
        for (var index = 0; index < count; index++)
        {
            id += BinaryPrimitives.ReadInt32LittleEndian(typeSymbols[(SymbolSidecarWriter.HeaderSize + index * EntrySize)..]);
            ids.Add(id);
        }
        return ids.ToImmutable();
    }
}
