// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using NetWasm;

namespace System.Collections.Generic
{
    // .NET's list, with memory of its own that growing, Dispose and Delete free. What the elements refer to stays the program's.
    public unsafe class List<T> : IEnumerable<T>, IDisposable
    {
        private const int DefaultCapacity = 4;

        private T* _items;
        private int _capacity;
        private int _size;
        private int _version;

        public List() { }

        public List(int capacity) => Capacity = capacity;

        ~List() => NativeMemory.Free(_items);

        public void Dispose() => this.Delete();

        public int Count => _size;

        public int Capacity
        {
            get => _capacity;
            set
            {
                if (value < _size) TrapRuntime.Trap();
                if (value != _capacity) NativeMemory.Free(Move(value));
            }
        }

        internal Span<T> Items => MemoryMarshal.CreateSpan(ref *_items, _size);

        public T this[int index]
        {
            get => Items[index];
            set
            {
                Items[index] = value;
                _version++;
            }
        }

        public void Add(T item)
        {
            if (_size == _capacity) Capacity = GrownCapacity(1);
            _items[_size++] = item;
            _version++;
        }

        public void Insert(int index, T item)
        {
            if ((uint)index > (uint)_size) TrapRuntime.Trap();
            if (_size == _capacity) Capacity = GrownCapacity(1);
            ShiftTo(index, index + 1);
            _items[index] = item;
        }

        internal void InsertRange(int index, ReadOnlySpan<T> items)
        {
            if ((uint)index > (uint)_size) TrapRuntime.Trap();
            if (items.Length == 0) return;
            // The items may be the list's own, so the memory they are in is freed last.
            T* left = items.Length > _capacity - _size ? Move(GrownCapacity(items.Length)) : null;
            ShiftTo(index, index + items.Length);
            items.CopyTo(Items.Slice(index));
            NativeMemory.Free(left);
        }

        public bool Remove(T item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)_size) TrapRuntime.Trap();
            ShiftTo(index + 1, index);
        }

        public void RemoveRange(int index, int count)
        {
            Items.Slice(index, count);
            if (count > 0) ShiftTo(index + count, index);
        }

        public void Clear()
        {
            _size = 0;
            _version++;
        }

        internal void SetCount(int count)
        {
            if (count < 0) TrapRuntime.Trap();
            if (count > _capacity) Capacity = GrownCapacity(count - _size);
            _size = count;
            _version++;
        }

        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity > _capacity) Capacity = GrownCapacity(capacity - _size);
            return _capacity;
        }

        public void TrimExcess()
        {
            if (_size < (int)(_capacity * 0.9)) Capacity = _size;
        }

        public bool Contains(T item) => IndexOf(item) >= 0;

        public int IndexOf(T item) => Items.IndexOf(item);

        public int IndexOf(T item, int index) => IndexOf(item, index, _size - index);

        public int IndexOf(T item, int index, int count)
        {
            int found = Items.Slice(index, count).IndexOf(item);
            return found < 0 ? -1 : index + found;
        }

        public int LastIndexOf(T item) => Items.LastIndexOf(item);

        public int BinarySearch(T item) => MemoryExtensions.BinarySearch(Items, item, default(DefaultOrder<T>));

        public int BinarySearch(T item, IComparer<T> comparer) =>
            comparer == null ? BinarySearch(item) : MemoryExtensions.BinarySearch(Items, item, comparer);

        public void CopyTo(T[] array) => CopyTo(array, 0);

        public void CopyTo(T[] array, int arrayIndex) => Items.CopyTo(new Span<T>(array).Slice(arrayIndex));

        public void CopyTo(int index, T[] array, int arrayIndex, int count) =>
            Items.Slice(index, count).CopyTo(new Span<T>(array).Slice(arrayIndex));

        public void Reverse()
        {
            Items.Reverse();
            _version++;
        }

        public void Reverse(int index, int count)
        {
            Items.Slice(index, count).Reverse();
            _version++;
        }

        public void Sort()
        {
            Items.Sort();
            _version++;
        }

        public void Sort(IComparer<T> comparer)
        {
            if (comparer == null) Items.Sort(); else Items.Sort(comparer);
            _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        // C# asks a class for these before it takes `new List<int> { 1, 2 }`.
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => Unsupported.Enumerator<T>();

        IEnumerator IEnumerable.GetEnumerator() => Unsupported.Enumerator<T>();

        // Twice the memory, or what `added` more elements need.
        private int GrownCapacity(int added) =>
            ElementMemory.Capacity(_capacity == 0 ? DefaultCapacity : 2 * (uint)_capacity, checked(_size + added));

        // Puts the elements into new memory, and returns the memory they were in.
        private T* Move(int capacity)
        {
            T* left = _items;
            _items = capacity == 0 ? null : ElementMemory.Allocate<T>(capacity);
            _capacity = capacity;
            ElementMemory.Copy(left, _items, _size);
            return left;
        }

        // Moves the elements after `index` to `target`, which makes room for others or closes a gap.
        private void ShiftTo(int index, int target)
        {
            ElementMemory.Copy(_items + index, _items + target, _size - index);
            _size += target - index;
            _version++;
        }

        public struct Enumerator
        {
            private readonly List<T> _list;
            private readonly int _version;
            private int _index;
            private T _current;

            internal Enumerator(List<T> list)
            {
                _list = list;
                _version = list._version;
            }

            public T Current => _current;

            // A list that changed stops the program, as it throws in .NET.
            public bool MoveNext()
            {
                if (_version != _list._version) TrapRuntime.Trap();
                if (_index >= _list._size) return false;
                _current = _list._items[_index++];
                return true;
            }
        }
    }
}
