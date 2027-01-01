// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm;

namespace System.Collections.Generic
{
    // .NET's set, with memory of its own that growing, Dispose and Delete free. What the elements refer to stays the program's.
    public unsafe class HashSet<T> : IEnumerable<T>, IDisposable
    {
        private struct NoValue { }

        private HashTable<T, NoValue> _table;
        private int _version;

        public HashSet() { }

        public HashSet(int capacity) : this(capacity, null) { }

        public HashSet(IEqualityComparer<T> comparer) => _table = new HashTable<T, NoValue>(comparer);

        public HashSet(int capacity, IEqualityComparer<T> comparer) : this(comparer) => _table.EnsureCapacity(capacity);

        ~HashSet() => _table.Free();

        public void Dispose() => this.Delete();

        public int Count => _table.Count;

        public int Capacity => _table.Capacity;

        public bool Add(T item)
        {
            int hashCode = _table.HashCode(item);
            if (_table.Find(item, hashCode) != null) return false;
            _table.Add(item, hashCode);
            _version++;
            return true;
        }

        public bool Contains(T item) => _table.Find(item, _table.HashCode(item)) != null;

        public bool TryGetValue(T equalValue, out T actualValue)
        {
            var entry = _table.Find(equalValue, _table.HashCode(equalValue));
            actualValue = entry == null ? default : entry->Key;
            return entry != null;
        }

        public bool Remove(T item) => _table.Remove(item, out _);

        public void Clear() => _table.Clear();

        public void CopyTo(T[] array) => CopyTo(array, 0);

        public void CopyTo(T[] array, int arrayIndex)
        {
            foreach (T item in this) array[arrayIndex++] = item;
        }

        public int EnsureCapacity(int capacity)
        {
            _table.EnsureCapacity(capacity);
            return _table.Capacity;
        }

        public void TrimExcess()
        {
            if (_table.Trim()) _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        // C# asks a class for these before it takes `new HashSet<int> { 1, 2 }`.
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => Unsupported.Enumerator<T>();

        IEnumerator IEnumerable.GetEnumerator() => Unsupported.Enumerator<T>();

        public struct Enumerator
        {
            private readonly HashSet<T> _set;
            private readonly int _version;
            private int _place;
            private T _current;

            internal Enumerator(HashSet<T> set)
            {
                _set = set;
                _version = set._version;
            }

            public readonly T Current => _current;

            // A set that got a new element stops the program, as it throws in .NET. Removing one is fine.
            public bool MoveNext()
            {
                if (_version != _set._version) TrapRuntime.Trap();
                var entry = _set._table.Next(ref _place);
                if (entry == null) return false;
                _current = entry->Key;
                return true;
            }
        }
    }
}
