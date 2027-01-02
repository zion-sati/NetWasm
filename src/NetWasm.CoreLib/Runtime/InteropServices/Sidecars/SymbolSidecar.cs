// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Sidecars
{
    using System.Buffers.Binary;
    using System.Runtime.CompilerServices;

    // A parsed symbols sidecar (the compiler's SymbolSidecarWriter format, a type's entries placed by PlaceTypes): its
    // entries' IDs and strings, read from the file's bytes as they are needed.
    internal sealed class SymbolSidecar
    {
        internal const uint Magic = 0x5953574E;
        internal const ushort MethodVersion = 1;
        internal const ushort TypeVersion = 2;
        internal const ushort TypeKind = 1;
        internal const ushort MethodKind = 2;
        internal const int BuildIdLength = 32;
        internal const int HeaderSize = 4 + 2 + 2 + BuildIdLength * sizeof(char) + 4 + 4;

        private readonly byte[] _bytes;
        private readonly int _stringsPerEntry;
        private readonly int _entrySize;
        private readonly int _characters;

        internal SymbolSidecar(byte[] bytes, int count, int stringsPerEntry)
        {
            _bytes = bytes ?? throw new ArgumentNullException();
            Count = count;
            _stringsPerEntry = stringsPerEntry;
            _entrySize = sizeof(int) + stringsPerEntry * sizeof(int) * 2;
            _characters = HeaderSize + count * _entrySize;
        }

        // Turns a type-symbols file's entries into what this class reads, in place: the file has each ID as the step from
        // the one before, and each offset from the start of its entry's own text. The entries must fit the file. Numbers no
        // compiler writes only come out as others, for SymbolSidecarParser to check like any.
        internal static void PlaceTypes(byte[] bytes, int count, int stringsPerEntry)
        {
            var fields = bytes.AsSpan(HeaderSize, count * (sizeof(int) + stringsPerEntry * sizeof(int) * 2));
            var id = 0;
            var text = 0;
            while (!fields.IsEmpty)
            {
                id += BinaryPrimitives.ReadInt32LittleEndian(fields);
                BinaryPrimitives.WriteInt32LittleEndian(fields, id);
                fields = fields[sizeof(int)..];
                var end = 0;
                for (var index = 0; index < stringsPerEntry; index++)
                {
                    var offset = BinaryPrimitives.ReadInt32LittleEndian(fields);
                    end = Math.Max(end, offset + BinaryPrimitives.ReadInt32LittleEndian(fields[sizeof(int)..]));
                    BinaryPrimitives.WriteInt32LittleEndian(fields, text + offset);
                    fields = fields[(sizeof(int) * 2)..];
                }
                text += end;
            }
        }

        internal int Count { get; }

        internal int Id(int entry) => ReadInt32(HeaderSize + entry * _entrySize);

        // The string's UTF-16 text, or none (a type without a namespace).
        internal ReadOnlySpan<char> Text(int entry, int index, out bool present)
        {
            var field = HeaderSize + entry * _entrySize + sizeof(int) + index * sizeof(int) * 2;
            var offset = ReadInt32(field);
            var length = ReadInt32(field + sizeof(int));
            present = length >= 0;
            return present
                ? MemoryMarshal.Cast<byte, char>(
                    _bytes.AsSpan(_characters + offset * sizeof(char), length * sizeof(char)))
                : default;
        }

        // Whether the string's field is none or a range inside the file's text.
        internal bool StringFits(int entry, int index)
        {
            var field = HeaderSize + entry * _entrySize + sizeof(int) + index * sizeof(int) * 2;
            var offset = ReadInt32(field);
            var length = ReadInt32(field + sizeof(int));
            return length == -1 || (length >= 0 && offset >= 0 && (long)offset + length <= CharacterCount);
        }

        internal string? String(int entry, int index)
        {
            var text = Text(entry, index, out var present);
            return present ? new string(text) : null;
        }

        internal int StringsPerEntry => _stringsPerEntry;

        internal ReadOnlySpan<byte> Header => _bytes.AsSpan(0, HeaderSize);

        internal ReadOnlySpan<byte> Entry(int entry) => _bytes.AsSpan(HeaderSize + entry * _entrySize, _entrySize);

        internal ReadOnlySpan<byte> Characters => _bytes.AsSpan(_characters);

        // A little-endian int32 of the file, whose entries SymbolSidecarParser has checked lie inside it before anything
        // reads them: one read with no bounds check of its own, as WebAssembly memory is little-endian.
        private int ReadInt32(int offset) =>
            Unsafe.ReadUnaligned<int>(ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_bytes), offset));

        internal int CharacterCount => (_bytes.Length - _characters) / sizeof(char);
    }
}
