// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;

namespace NetWasm.Compiler.Symbols;

// Reads what the compiler itself wrote and kept, so the format (SymbolSidecarWriter) is not checked again.
internal sealed class TypeSymbolReader : ITypeSymbolReader
{
    private const int NumberSize = sizeof(int), StringSize = NumberSize * 2, StringsPerEntry = 4;

    public ImmutableArray<SymbolSidecarEntry> Read(byte[] typeSymbols)
    {
        ArgumentNullException.ThrowIfNull(typeSymbols);
        var count = Number(typeSymbols, SymbolSidecarWriter.HeaderSize - StringSize);
        var at = SymbolSidecarWriter.HeaderSize;
        var text = at + count * (NumberSize + StringsPerEntry * StringSize);
        var id = 0;
        var entries = ImmutableArray.CreateBuilder<SymbolSidecarEntry>(count);
        for (var entry = 0; entry < count; entry++)
        {
            id += Number(typeSymbols, at);
            at += NumberSize;
            var end = 0;
            var strings = ImmutableArray.CreateBuilder<string?>(StringsPerEntry);
            for (var index = 0; index < StringsPerEntry; index++, at += StringSize)
            {
                var (offset, length) = (Number(typeSymbols, at), Number(typeSymbols, at + NumberSize));
                strings.Add(length < 0 ? null : Encoding.Unicode.GetString(typeSymbols, text + offset * sizeof(char), length * sizeof(char)));
                end = Math.Max(end, offset + length);
            }
            entries.Add(new(id, strings.MoveToImmutable()));
            text += end * sizeof(char);
        }
        return entries.MoveToImmutable();
    }

    private static int Number(byte[] bytes, int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
}
