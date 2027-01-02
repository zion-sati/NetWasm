// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using NetWasm;

namespace System.Collections.Generic
{
    // .NET's queue, with memory of its own that growing, Dispose and Delete free. What the elements refer to stays the program's.
    public unsafe class Queue<T> : IEnumerable<T>, IDisposable
    {
        private const int LeastGrowth = 4;

        // The elements go on at the start of the memory when they reach its end.
        private T* _items;
        private int _capacity;
        private int _head;
        private int _size;
        private int _version;

        public Queue() { }

        public Queue(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > 0) Resize(capacity);
        }

        ~Queue() => NativeMemory.Free(_items);

        public void Dispose() => this.Delete();

        public int Count => _size;

        public int Capacity => _capacity;

        public void Enqueue(T item)
        {
            if (_size == _capacity) EnsureCapacity(checked(_size + 1));
            *Place(_size++) = item;
            _version++;
        }

        public T Peek()
        {
            if (!TryPeek(out T result)) TrapRuntime.Trap();
            return result;
        }

        public T Dequeue()
        {
            if (!TryDequeue(out T result)) TrapRuntime.Trap();
            return result;
        }

        public bool TryPeek(out T result)
        {
            bool any = _size > 0;
            result = any ? _items[_head] : default;
            return any;
        }

        public bool TryDequeue(out T result)
        {
            if (!TryPeek(out result)) return false;
            if (++_head == _capacity) _head = 0;
            _size--;
            _version++;
            return true;
        }

        public bool Contains(T item)
        {
            for (int index = 0; index < _size; index++)
            {
                if (EqualityComparer<T>.Default.Equals(*Place(index), item)) return true;
            }
            return false;
        }

        public void Clear()
        {
            _head = 0;
            _size = 0;
            _version++;
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            Span<T> target = new Span<T>(array).Slice(arrayIndex, _size);
            for (int index = 0; index < target.Length; index++) target[index] = *Place(index);
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > _capacity) Resize(ElementMemory.Capacity((uint)_capacity + Math.Max((uint)_capacity, LeastGrowth), capacity));
            return _capacity;
        }

        public void TrimExcess()
        {
            if (_size < (int)(_capacity * 0.9)) Resize(_size);
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => Unsupported.Enumerator<T>();

        IEnumerator IEnumerable.GetEnumerator() => Unsupported.Enumerator<T>();

        // Of the element that so many are in front of.
        private T* Place(int index)
        {
            int left = _capacity - _head;
            return _items + (index < left ? _head + index : index - left);
        }

        private void Resize(int capacity)
        {
            T* left = _items;
            T* items = ElementMemory.Allocate<T>(capacity);
            for (int index = 0; index < _size; index++) items[index] = *Place(index);
            NativeMemory.Free(left);
            _items = items;
            _capacity = capacity;
            _head = 0;
            _version++;
        }

        public struct Enumerator
        {
            private readonly Queue<T> _queue;
            private readonly int _version;
            private int _index;
            private T _current;

            internal Enumerator(Queue<T> queue)
            {
                _queue = queue;
                _version = queue._version;
            }

            public readonly T Current => _current;

            // A queue that changed stops the program, as it throws in .NET.
            public bool MoveNext()
            {
                if (_version != _queue._version) TrapRuntime.Trap();
                if (_index == _queue._size) return false;
                _current = *_queue.Place(_index++);
                return true;
            }
        }
    }
}
