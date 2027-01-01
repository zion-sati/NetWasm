// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Text;

namespace NetWasm.Compiler.Tests.Symbols;

// Reads the sidecar format independently of the writer: header fields, then every entry's ID and strings.
internal sealed record SymbolSidecarContents(
    uint Magic,
    ushort Version,
    ushort Kind,
    string BuildId,
    IReadOnlyList<(int Id, string?[] Strings)> Entries)
{
    public static SymbolSidecarContents Read(byte[] bytes)
    {
        var span = bytes.AsSpan();
        var buildId = Encoding.Unicode.GetString(span.Slice(8, 64));
        var count = BinaryPrimitives.ReadInt32LittleEndian(span[72..]);
        var stringsPerEntry = BinaryPrimitives.ReadInt32LittleEndian(span[76..]);
        var entrySize = 4 + stringsPerEntry * 8;
        var characters = 80 + count * entrySize;
        // A type's ID is the step from the one before, and its strings are in a text of its own after that of the entry before.
        var ofTypes = BinaryPrimitives.ReadUInt16LittleEndian(span[6..]) == 1;
        var id = 0;
        var entries = new List<(int, string?[])>();
        for (var entry = 0; entry < count; entry++)
        {
            var field = 80 + entry * entrySize;
            var strings = new string?[stringsPerEntry];
            var end = 0;
            for (var index = 0; index < stringsPerEntry; index++)
            {
                var offset = BinaryPrimitives.ReadInt32LittleEndian(span[(field + 4 + index * 8)..]);
                var length = BinaryPrimitives.ReadInt32LittleEndian(span[(field + 8 + index * 8)..]);
                strings[index] = length < 0
                    ? null
                    : Encoding.Unicode.GetString(span.Slice(characters + offset * 2, length * 2));
                end = Math.Max(end, offset + length);
            }
            id = BinaryPrimitives.ReadInt32LittleEndian(span[field..]) + (ofTypes ? id : 0);
            entries.Add((id, strings));
            if (ofTypes) characters += end * 2;
        }
        return new(
            BinaryPrimitives.ReadUInt32LittleEndian(span),
            BinaryPrimitives.ReadUInt16LittleEndian(span[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(span[6..]),
            buildId,
            entries);
    }

    // The display text of each type entry, or each method entry's frame text.
    public IEnumerable<string?> Texts => Entries.Select(entry => entry.Strings[^1]);
}
