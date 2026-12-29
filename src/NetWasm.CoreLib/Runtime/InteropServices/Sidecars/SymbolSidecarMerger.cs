// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.Sidecars
{
    using System.Buffers.Binary;

    // One file with the entries of a program's type symbols and of those an edit adds, which the compiler wrote. An entry both
    // have is the added one's.
    internal sealed class SymbolSidecarMerger
    {
        internal SymbolSidecar Merge(SymbolSidecar installed, ReadOnlySpan<byte> added)
        {
            if (installed == null)
            {
                throw new ArgumentNullException();
            }
            var file = added.ToArray();
            var addedCount = BinaryPrimitives.ReadInt32LittleEndian(added[(SymbolSidecar.HeaderSize - sizeof(int) * 2)..]);
            SymbolSidecar.PlaceTypes(file, addedCount, installed.StringsPerEntry);
            var other = new SymbolSidecar(file, addedCount, installed.StringsPerEntry);
            var count = CountMerged(installed, other);
            var entrySize = sizeof(int) + installed.StringsPerEntry * sizeof(int) * 2;
            var characters = SymbolSidecar.HeaderSize + count * entrySize;
            var bytes = new byte[characters + (installed.CharacterCount + other.CharacterCount) * sizeof(char)];
            installed.Header.CopyTo(bytes);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SymbolSidecar.HeaderSize - sizeof(int) * 2), count);
            installed.Characters.CopyTo(bytes.AsSpan(characters));
            other.Characters.CopyTo(bytes.AsSpan(characters + installed.CharacterCount * sizeof(char)));
            var left = 0;
            var right = 0;
            for (var entry = 0; entry < count; entry++)
            {
                var target = bytes.AsSpan(SymbolSidecar.HeaderSize + entry * entrySize, entrySize);
                if (right < other.Count && (left == installed.Count || other.Id(right) <= installed.Id(left)))
                {
                    if (left < installed.Count && installed.Id(left) == other.Id(right))
                    {
                        left++;
                    }
                    other.Entry(right++).CopyTo(target);
                    for (var offset = sizeof(int); offset < entrySize; offset += sizeof(int) * 2)
                    {
                        BinaryPrimitives.WriteInt32LittleEndian(target[offset..],
                            BinaryPrimitives.ReadInt32LittleEndian(target[offset..]) + installed.CharacterCount);
                    }
                }
                else
                {
                    installed.Entry(left++).CopyTo(target);
                }
            }
            return new SymbolSidecar(bytes, count, installed.StringsPerEntry);
        }

        private static int CountMerged(SymbolSidecar installed, SymbolSidecar added)
        {
            var count = installed.Count + added.Count;
            var left = 0;
            for (var right = 0; right < added.Count; right++)
            {
                while (left < installed.Count && installed.Id(left) < added.Id(right))
                {
                    left++;
                }
                if (left < installed.Count && installed.Id(left) == added.Id(right))
                {
                    count--;
                }
            }
            return count;
        }
    }
}
