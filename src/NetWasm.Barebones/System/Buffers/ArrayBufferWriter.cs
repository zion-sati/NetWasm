// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using NetWasm;

namespace System.Buffers
{
    // .NET's, with memory of its own that growing, Dispose and Delete free. A span it handed out is gone when it grows.
    public sealed unsafe class ArrayBufferWriter<T> : IBufferWriter<T>, IDisposable
    {
        private const int FirstCapacity = 256;

        private T* _items;
        private int _capacity;
        private int _count;

        public ArrayBufferWriter() { }

        public ArrayBufferWriter(int initialCapacity)
        {
            if (initialCapacity <= 0) TrapRuntime.Trap();
            Resize(initialCapacity);
        }

        ~ArrayBufferWriter() => NativeMemory.Free(_items);

        public void Dispose() => this.Delete();

        public ReadOnlySpan<T> WrittenSpan => MemoryMarshal.CreateSpan(ref *_items, _count);

        public int WrittenCount => _count;

        public int Capacity => _capacity;

        public int FreeCapacity => _capacity - _count;

        public void Clear()
        {
            NativeMemory.Clear(_items, (nuint)_count * (nuint)sizeof(T));
            _count = 0;
        }

        public void ResetWrittenCount() => _count = 0;

        public void Advance(int count)
        {
            if ((uint)count > (uint)FreeCapacity) TrapRuntime.Trap();
            _count += count;
        }

        // What it holds is not set.
        public Span<T> GetSpan(int sizeHint = 0)
        {
            if (sizeHint < 0) TrapRuntime.Trap();
            sizeHint = Math.Max(sizeHint, 1);
            if (sizeHint > FreeCapacity)
            {
                int growth = Math.Max(sizeHint, _capacity == 0 ? FirstCapacity : _capacity);
                Resize(ElementMemory.Capacity((uint)_capacity + (uint)growth, checked(_count + sizeHint)));
            }
            return MemoryMarshal.CreateSpan(ref *(_items + _count), FreeCapacity);
        }

        private void Resize(int capacity)
        {
            T* items = ElementMemory.Allocate<T>(capacity);
            ElementMemory.Copy(_items, items, _count);
            NativeMemory.Free(_items);
            _items = items;
            _capacity = capacity;
        }
    }
}
