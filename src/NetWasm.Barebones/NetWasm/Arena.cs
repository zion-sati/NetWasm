// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // Memory that is all freed at once. The value is one pointer: a copy of it is the same arena.
    public readonly unsafe struct Arena : IDisposable
    {
        private readonly ArenaBlocks* _blocks;

        public Arena() => _blocks = ArenaBlocks.Create();

        // Starts in the caller's memory, and calls malloc only when that is full.
        public Arena(Span<byte> memory) => _blocks = ArenaBlocks.Create(memory);

        // Values that are zero. Nothing the arena hands out moves, and it is gone with the arena.
        public Span<T> Span<T>(int count)
        {
            if (count < 0) TrapRuntime.Trap();
            nuint size = checked((nuint)(uint)count * (nuint)sizeof(T));
            void* memory = Blocks->Allocate(size);
            NativeMemory.Clear(memory, size);
            return MemoryMarshal.CreateSpan(ref *(T*)memory, count);
        }

        public string String(ReadOnlySpan<char> value)
        {
            var text = new ArenaText(Blocks, value.Length);
            GrowingText.AppendText(ref text, value);
            return text.End();
        }

        public string String([InterpolatedStringHandlerArgument("")] ref ArenaStringHandler handler) => handler.End();

        // A string for the caller to write: what its characters are before that is not set.
        public string String(int length, out Span<char> characters)
        {
            var text = new ArenaText(Blocks, length) { Length = length };
            characters = text.Characters;
            return text.End();
        }

        // The arena deletes the object when it is emptied or freed, the last one first.
        public T Own<T>(T value) where T : class
        {
            Blocks->Own(value);
            return value;
        }

        // Empties the arena and keeps its memory.
        public void Reset() => Blocks->Reset();

        public void Dispose() => Blocks->Free();

        // A default arena has none, and the program stops there.
        internal ArenaBlocks* Blocks
        {
            get
            {
                if (_blocks == null) TrapRuntime.Trap();
                return _blocks;
            }
        }
    }
}
