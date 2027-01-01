// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // Characters in memory from malloc, for the owner to free.
    internal unsafe struct HeapText : ITextMemory
    {
        private const int DefaultCapacity = 16;

        private char* _characters;
        private int _capacity;

        public int Length { get; set; }

        public readonly Span<char> Characters => new Span<char>(_characters, _capacity);

        public void Grow(int added) => Resize(ElementMemory.Capacity(Math.Max(2 * (uint)_capacity, DefaultCapacity), checked(Length + added)));

        internal void EnsureCapacity(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > _capacity) Grow(capacity - Length);
        }

        internal readonly void Free() => NativeMemory.Free(_characters);

        private void Resize(int capacity)
        {
            var characters = ElementMemory.Allocate<char>(capacity);
            ElementMemory.Copy(_characters, characters, Length);
            NativeMemory.Free(_characters);
            _characters = characters;
            _capacity = capacity;
        }
    }
}
