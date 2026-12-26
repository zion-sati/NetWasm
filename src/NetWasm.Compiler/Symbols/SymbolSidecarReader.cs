// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Text;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

// Reads what the compiler itself wrote and kept, so the format (SymbolSidecarWriter) is not checked again.
internal sealed class SymbolSidecarReader : ISymbolSidecarReader
{
    private const int EntrySize = sizeof(int) * 3;

    public ImmutableArray<WasmStackTraceSymbol> Read(ReadOnlySpan<byte> methodSymbols)
    {
        var count = BinaryPrimitives.ReadInt32LittleEndian(methodSymbols[(SymbolSidecarWriter.HeaderSize - sizeof(int) * 2)..]);
        var characters = methodSymbols[(SymbolSidecarWriter.HeaderSize + count * EntrySize)..];
        var symbols = ImmutableArray.CreateBuilder<WasmStackTraceSymbol>(count);
        for (var index = 0; index < count; index++)
        {
            var entry = methodSymbols[(SymbolSidecarWriter.HeaderSize + index * EntrySize)..];
            var offset = BinaryPrimitives.ReadInt32LittleEndian(entry[sizeof(int)..]);
            var length = BinaryPrimitives.ReadInt32LittleEndian(entry[(sizeof(int) * 2)..]);
            symbols.Add(new(BinaryPrimitives.ReadInt32LittleEndian(entry),
                Encoding.Unicode.GetString(characters.Slice(offset * sizeof(char), length * sizeof(char)))));
        }
        return symbols.MoveToImmutable();
    }
}
