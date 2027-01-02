// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using NetWasm;

namespace System.Collections.Generic
{
    // .NET's stack, with memory of its own that growing, Dispose and Delete free. What the elements refer to stays the program's.
    public unsafe class Stack<T> : IEnumerable<T>, IDisposable
    {
        private const int DefaultCapacity = 4;

        private T* _items;
        private int _capacity;
        private int _size;
        private int _version;

        public Stack() { }

        public Stack(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > 0) Resize(capacity);
        }

        ~Stack() => NativeMemory.Free(_items);

        public void Dispose() => this.Delete();

        public int Count => _size;

        public int Capacity => _capacity;

        public void Push(T item)
        {
            if (_size == _capacity) EnsureCapacity(checked(_size + 1));
            _items[_size++] = item;
            _version++;
        }

        public T Peek()
        {
            if (!TryPeek(out T result)) TrapRuntime.Trap();
            return result;
        }

        public T Pop()
        {
            if (!TryPop(out T result)) TrapRuntime.Trap();
            return result;
        }

        public bool TryPeek(out T result)
        {
            bool any = _size > 0;
            result = any ? _items[_size - 1] : default;
            return any;
        }

        public bool TryPop(out T result)
        {
            if (!TryPeek(out result)) return false;
            _size--;
            _version++;
            return true;
        }

        public bool Contains(T item) => MemoryMarshal.CreateSpan(ref *_items, _size).LastIndexOf(item) >= 0;

        public void Clear()
        {
            _size = 0;
            _version++;
        }

        // From the top down, as a loop meets them.
        public void CopyTo(T[] array, int arrayIndex)
        {
            Span<T> target = new Span<T>(array).Slice(arrayIndex, _size);
            MemoryMarshal.CreateSpan(ref *_items, _size).CopyTo(target);
            target.Reverse();
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > _capacity) Resize(ElementMemory.Capacity(_capacity == 0 ? DefaultCapacity : 2 * (uint)_capacity, capacity));
            return _capacity;
        }

        public void TrimExcess()
        {
            if (_size < (int)(_capacity * 0.9)) Resize(_size);
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => Unsupported.Enumerator<T>();

        IEnumerator IEnumerable.GetEnumerator() => Unsupported.Enumerator<T>();

        private void Resize(int capacity)
        {
            T* left = _items;
            _items = ElementMemory.Allocate<T>(capacity);
            _capacity = capacity;
            ElementMemory.Copy(left, _items, _size);
            NativeMemory.Free(left);
        }

        public struct Enumerator
        {
            private readonly Stack<T> _stack;
            private readonly int _version;
            private int _left;
            private T _current;

            internal Enumerator(Stack<T> stack)
            {
                _stack = stack;
                _version = stack._version;
                _left = stack._size;
            }

            public readonly T Current => _current;

            // A stack that changed stops the program, as it throws in .NET.
            public bool MoveNext()
            {
                if (_version != _stack._version) TrapRuntime.Trap();
                if (_left == 0) return false;
                _current = _stack._items[--_left];
                return true;
            }
        }
    }
}
