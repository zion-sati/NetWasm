// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

namespace NetWasm
{
    // A string while it is written into an arena, which can hand out other memory at the same time.
    internal unsafe struct ArenaText : ITextMemory
    {
        private readonly ArenaBlocks* _blocks;
        private byte* _text;
        private int _capacity;

        internal ArenaText(ArenaBlocks* blocks, int capacity)
        {
            ObjectAllocator.CheckStringLength(capacity);
            _blocks = blocks;
            _capacity = capacity;
            _text = (byte*)blocks->Allocate(ObjectAllocator.StringSize(capacity));
        }

        public int Length { get; set; }

        public readonly Span<char> Characters => new Span<char>(_text + ObjectAllocator.StringSize(-1), _capacity);

        public void Grow(int added)
        {
            int capacity = ElementMemory.Capacity(2 * (uint)_capacity, checked(Length + added));
            ObjectAllocator.CheckStringLength(capacity);
            nuint size = ObjectAllocator.StringSize(capacity);
            if (!_blocks->TryResize(_text, ObjectAllocator.StringSize(_capacity), size))
            {
                var text = (byte*)_blocks->Allocate(size);
                ElementMemory.Copy(_text, text, (int)ObjectAllocator.StringSize(Length));
                _text = text;
            }
            _capacity = capacity;
        }

        // Gives back the memory that the string does not need, when nothing came after it.
        internal readonly string End()
        {
            _blocks->TryResize(_text, ObjectAllocator.StringSize(_capacity), ObjectAllocator.StringSize(Length));
            return ObjectAllocator.WriteString(_text, Length);
        }
    }
}
