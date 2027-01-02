// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using NetWasm;

namespace System.Collections.Generic
{
    // .NET's dictionary, with memory of its own that growing, Dispose and Delete free. The keys and values stay the program's.
    public unsafe class Dictionary<TKey, TValue> : IEnumerable<KeyValuePair<TKey, TValue>>, IDisposable
    {
        private HashTable<TKey, TValue> _table;
        private int _version;

        public Dictionary() { }

        public Dictionary(int capacity) : this(capacity, null) { }

        public Dictionary(IEqualityComparer<TKey> comparer) => _table = new HashTable<TKey, TValue>(comparer);

        public Dictionary(int capacity, IEqualityComparer<TKey> comparer) : this(comparer) => _table.EnsureCapacity(capacity);

        ~Dictionary() => _table.Free();

        public void Dispose() => this.Delete();

        public int Count => _table.Count;

        public int Capacity => _table.Capacity;

        public KeyCollection Keys => new KeyCollection(this);

        public ValueCollection Values => new ValueCollection(this);

        public TValue this[TKey key]
        {
            get
            {
                var entry = Find(key);
                if (entry == null) TrapRuntime.Trap();
                return entry->Value;
            }
            set
            {
                CheckKey(key);
                int hashCode = _table.HashCode(key);
                var entry = _table.Find(key, hashCode);
                if (entry == null) entry = NewEntry(key, hashCode);
                entry->Value = value;
            }
        }

        public void Add(TKey key, TValue value)
        {
            if (!TryAdd(key, value)) TrapRuntime.Trap();
        }

        public bool TryAdd(TKey key, TValue value)
        {
            CheckKey(key);
            int hashCode = _table.HashCode(key);
            if (_table.Find(key, hashCode) != null) return false;
            NewEntry(key, hashCode)->Value = value;
            return true;
        }

        public bool ContainsKey(TKey key) => Find(key) != null;

        public bool ContainsValue(TValue value)
        {
            foreach (TValue kept in Values)
            {
                if (EqualityComparer<TValue>.Default.Equals(kept, value)) return true;
            }
            return false;
        }

        public bool TryGetValue(TKey key, out TValue value)
        {
            var entry = Find(key);
            value = entry == null ? default : entry->Value;
            return entry != null;
        }

        public bool Remove(TKey key) => Remove(key, out _);

        public bool Remove(TKey key, out TValue value)
        {
            CheckKey(key);
            return _table.Remove(key, out value);
        }

        public void Clear() => _table.Clear();

        public int EnsureCapacity(int capacity)
        {
            if (_table.EnsureCapacity(capacity)) _version++;
            return _table.Capacity;
        }

        public void TrimExcess()
        {
            if (_table.Trim()) _version++;
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        // C# asks a class for these before it takes `new Dictionary<int, int> { { 1, 2 } }`.
        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() =>
            Unsupported.Enumerator<KeyValuePair<TKey, TValue>>();

        IEnumerator IEnumerable.GetEnumerator() => Unsupported.Enumerator<TKey>();

        internal HashTable<TKey, TValue>.Entry* Find(TKey key)
        {
            CheckKey(key);
            return _table.Find(key, _table.HashCode(key));
        }

        // The place of the key's value, which is default in one that is new.
        internal ref TValue GetOrAdd(TKey key, out bool exists)
        {
            CheckKey(key);
            int hashCode = _table.HashCode(key);
            var entry = _table.Find(key, hashCode);
            exists = entry != null;
            if (!exists)
            {
                entry = NewEntry(key, hashCode);
                entry->Value = default;
            }
            return ref entry->Value;
        }

        private HashTable<TKey, TValue>.Entry* NewEntry(TKey key, int hashCode)
        {
            _version++;
            return _table.Add(key, hashCode);
        }

        private static void CheckKey(TKey key)
        {
            if (key == null) TrapRuntime.Trap();
        }

        public struct Enumerator
        {
            private readonly Dictionary<TKey, TValue> _dictionary;
            private readonly int _version;
            private int _place;
            private KeyValuePair<TKey, TValue> _current;

            internal Enumerator(Dictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
                _version = dictionary._version;
            }

            public readonly KeyValuePair<TKey, TValue> Current => _current;

            // A dictionary that got a new key stops the program, as it throws in .NET. Removing one is fine.
            public bool MoveNext()
            {
                if (_version != _dictionary._version) TrapRuntime.Trap();
                var entry = _dictionary._table.Next(ref _place);
                if (entry == null) return false;
                _current = new KeyValuePair<TKey, TValue>(entry->Key, entry->Value);
                return true;
            }
        }

        // A value here, so that asking for the keys makes no object.
        public readonly struct KeyCollection
        {
            private readonly Dictionary<TKey, TValue> _dictionary;

            internal KeyCollection(Dictionary<TKey, TValue> dictionary) => _dictionary = dictionary;

            public int Count => _dictionary.Count;

            public bool Contains(TKey item) => _dictionary.ContainsKey(item);

            public void CopyTo(TKey[] array, int index)
            {
                foreach (TKey key in this) array[index++] = key;
            }

            public Enumerator GetEnumerator() => new Enumerator(_dictionary);

            public struct Enumerator
            {
                private Dictionary<TKey, TValue>.Enumerator _entries;

                internal Enumerator(Dictionary<TKey, TValue> dictionary) => _entries = dictionary.GetEnumerator();

                public readonly TKey Current => _entries.Current.Key;

                public bool MoveNext() => _entries.MoveNext();
            }
        }

        public readonly struct ValueCollection
        {
            private readonly Dictionary<TKey, TValue> _dictionary;

            internal ValueCollection(Dictionary<TKey, TValue> dictionary) => _dictionary = dictionary;

            public int Count => _dictionary.Count;

            public void CopyTo(TValue[] array, int index)
            {
                foreach (TValue value in this) array[index++] = value;
            }

            public Enumerator GetEnumerator() => new Enumerator(_dictionary);

            public struct Enumerator
            {
                private Dictionary<TKey, TValue>.Enumerator _entries;

                internal Enumerator(Dictionary<TKey, TValue> dictionary) => _entries = dictionary.GetEnumerator();

                public readonly TValue Current => _entries.Current.Value;

                public bool MoveNext() => _entries.MoveNext();
            }
        }
    }
}
