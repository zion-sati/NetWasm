// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // The arena's memory, a chain of blocks. This is at the start of the first one.
    internal unsafe struct ArenaBlocks
    {
        // Each allocation starts at a multiple of it.
        private const int Alignment = 8;
        private const int FirstSize = 1024;
        private const int LargestSize = 64 * 1024;

        private struct Block
        {
            internal Block* Next;
            internal byte* End;
        }

        private struct OwnedObject
        {
            internal OwnedObject* Next;
            internal void* Object;
        }

        // Only Own sets it. In a program that never calls Own, nwc reads it as false and leaves out the code that deletes objects.
        private static bool s_ownsObjects;

        private Block _first;
        private Block* _block;
        private byte* _place;
        private bool _isCallers;
        private OwnedObject* _owned;

        internal static ArenaBlocks* Create() => Start(ElementMemory.Allocate<byte>(FirstSize), FirstSize, false);

        internal static ArenaBlocks* Create(Span<byte> memory) =>
            memory.Length < sizeof(ArenaBlocks) + 2 * Alignment ? Create() : Start((byte*)Unsafe.AsPointer(ref memory[0]), memory.Length, true);

        private static ArenaBlocks* Start(byte* memory, int length, bool isCallers)
        {
            var blocks = (ArenaBlocks*)Aligned(memory);
            blocks->_first.Next = null;
            blocks->_first.End = End(memory, (nuint)length);
            blocks->_isCallers = isCallers;
            blocks->_owned = null;
            blocks->Reset();
            return blocks;
        }

        internal void Reset()
        {
            DeleteOwned();
            fixed (ArenaBlocks* blocks = &this)
            {
                _block = &blocks->_first;
                _place = Aligned((byte*)(blocks + 1));
            }
        }

        internal void Free()
        {
            DeleteOwned();
            for (Block* block = _first.Next; block != null;)
            {
                Block* next = block->Next;
                NativeMemory.Free(block);
                block = next;
            }
            if (_isCallers) return;
            fixed (ArenaBlocks* blocks = &this) NativeMemory.Free(blocks);
        }

        internal void Own(object value)
        {
            var owned = (OwnedObject*)Allocate((nuint)sizeof(OwnedObject));
            owned->Next = _owned;
            owned->Object = *(void**)&value;
            _owned = owned;
            s_ownsObjects = true;
        }

        // The last one first. A destructor may use the arena, and give it another object.
        private void DeleteOwned()
        {
            if (!s_ownsObjects) return;
            while (_owned != null)
            {
                OwnedObject* owned = _owned;
                _owned = owned->Next;
                Memory.Delete(*(object*)&owned->Object);
            }
        }

        // What the memory holds is not set.
        internal void* Allocate(nuint size)
        {
            if (size > Left(_place)) FindBlock(size);
            byte* memory = _place;
            _place = Aligned(memory + size);
            return memory;
        }

        // Changes the size of the memory that was handed out last, and says whether it could.
        internal bool TryResize(void* memory, nuint size, nuint newSize)
        {
            if (Aligned((byte*)memory + size) != _place || newSize > Left((byte*)memory)) return false;
            _place = Aligned((byte*)memory + newSize);
            return true;
        }

        private readonly nuint Left(byte* place) => (nuint)(_block->End - place);

        // Goes on in the next block that has the room: one that Reset kept, or a new one.
        private void FindBlock(nuint size)
        {
            do
            {
                if (_block->Next == null) _block->Next = NewBlock(size);
                _block = _block->Next;
                _place = Aligned((byte*)(_block + 1));
            }
            while (size > Left(_place));
        }

        private readonly Block* NewBlock(nuint size)
        {
            nuint least = checked(size + (nuint)sizeof(Block) + 2 * Alignment);
            nuint twice = 2 * (nuint)(_block->End - (byte*)_block);
            nuint length = Math.Max(least, Math.Min(Math.Max(twice, FirstSize), LargestSize));
            var block = (Block*)NativeMemory.Alloc(length);
            if (block == null) TrapRuntime.Trap();
            block->Next = null;
            block->End = End((byte*)block, length);
            return block;
        }

        private static byte* Aligned(byte* place) => (byte*)((nuint)place + (Alignment - 1) & ~(nuint)(Alignment - 1));

        private static byte* End(byte* start, nuint length) => (byte*)((nuint)start + length & ~(nuint)(Alignment - 1));
    }
}
