// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers.Binary;
using System.Text;

namespace NetWasm.Compiler.Symbols;

/// <summary>
/// A symbols sidecar the compiler itself wrote, read in place: a large program's names are tens of megabytes, and an edit asks
/// for a few. The format is <see cref="SymbolSidecarWriter"/>'s.
/// </summary>
internal readonly struct SymbolSidecarView(byte[] bytes)
{
    private const int NumberSize = sizeof(int), StringSize = NumberSize * 2, BuildIdAt = 8;
    private const int CountAt = SymbolSidecarWriter.HeaderSize - StringSize;

    public byte[] Bytes => bytes;
    public int Count => Number(CountAt);
    public int EntrySize => NumberSize + Number(CountAt + NumberSize) * StringSize;
    public ReadOnlySpan<byte> Entries => bytes.AsSpan(SymbolSidecarWriter.HeaderSize, Count * EntrySize);
    public ReadOnlySpan<byte> Characters => bytes.AsSpan(SymbolSidecarWriter.HeaderSize + Count * EntrySize);
    public string BuildId => Encoding.Unicode.GetString(bytes, BuildIdAt, SymbolSidecarWriter.BuildIdLength * sizeof(char));

    public int Id(int entry) => Number(At(entry));

    // The first of an entry's strings, the only one of a method's.
    public string Name(int entry) => Encoding.Unicode.GetString(
        Characters.Slice(Number(At(entry) + NumberSize) * sizeof(char), Length(entry) * sizeof(char)));

    public int Length(int entry) => Number(At(entry) + StringSize);

    // The entry of a symbol, or the complement of where it would stand: entries are in ID order.
    public int Find(int id)
    {
        var (low, high) = (0, Count - 1);
        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            var found = Id(middle);
            if (found == id) return middle;
            if (found < id) low = middle + 1;
            else high = middle - 1;
        }
        return ~low;
    }

    private int At(int entry) => SymbolSidecarWriter.HeaderSize + entry * EntrySize;

    private int Number(int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
}
