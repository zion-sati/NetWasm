// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.GarbageCollection;

// A set of a method's instruction offsets: one bit for each byte of its IL up to the highest offset added. Asked only
// whether it holds an offset, it is built without the node per element an immutable hash set allocates.
public sealed class InstructionOffsetSet
{
    private readonly ulong[] _bits;

    private InstructionOffsetSet(ulong[] bits) => _bits = bits;

    public static InstructionOffsetSet Empty { get; } = new([]);

    internal bool Contains(int offset) =>
        (uint)(offset >> 6) < (uint)_bits.Length && (_bits[offset >> 6] & (1UL << offset)) != 0;

    public sealed class Builder
    {
        private ulong[] _bits = [];

        internal void Add(int offset)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(offset);
            var word = offset >> 6;
            if (word >= _bits.Length) Array.Resize(ref _bits, Math.Max(word + 1, _bits.Length * 2));
            _bits[word] |= 1UL << offset;
        }

        internal InstructionOffsetSet ToSet() => _bits.Length == 0 ? Empty : new([.. _bits]);
    }
}
