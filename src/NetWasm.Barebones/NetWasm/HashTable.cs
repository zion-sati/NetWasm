// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // What Dictionary and HashSet keep. The entries stay in the order they came in, and one takes the place that was given up last, so
    // a loop meets them in .NET's order. An entry is named by its place and one, and 0 names none.
    internal unsafe struct HashTable<TKey, TValue>
    {
        private const int LeastCapacity = 4;

        internal struct Entry
        {
            // The next entry of the same bucket. In a place that was given up, the complement of the one given up before it.
            internal int Next;
            internal int HashCode;
            internal TKey Key;
            internal TValue Value;
        }

        // The entries, and after them as many buckets, each the first entry of its own.
        private Entry* _entries;
        private int _capacity;
        private int _used;
        private int _free;
        private int _freeCount;
        private readonly IEqualityComparer<TKey> _comparer;

        internal HashTable(IEqualityComparer<TKey> comparer)
        {
            this = default;
            _comparer = comparer;
        }

        internal readonly int Count => _used - _freeCount;

        internal readonly int Capacity => _capacity;

        internal readonly void Free() => NativeMemory.Free(_entries);

        internal readonly int HashCode(TKey key) =>
            _comparer == null ? EqualityComparer<TKey>.Default.GetHashCode(key) : key == null ? 0 : _comparer.GetHashCode(key);

        internal readonly Entry* Find(TKey key, int hashCode)
        {
            if (_capacity == 0) return null;
            for (int name = *Bucket(hashCode); name != 0; name = _entries[name - 1].Next)
            {
                if (Matches(_entries + name - 1, key, hashCode)) return _entries + name - 1;
            }
            return null;
        }

        // An entry for a key that the table has none for. It has no value yet.
        internal Entry* Add(TKey key, int hashCode)
        {
            int name = _free;
            if (name != 0)
            {
                _free = ~_entries[name - 1].Next;
                _freeCount--;
            }
            else
            {
                if (_used == _capacity) Resize(checked(_used + 1));
                name = ++_used;
            }
            Entry* entry = _entries + name - 1;
            entry->HashCode = hashCode;
            entry->Key = key;
            Link(name);
            return entry;
        }

        internal bool Remove(TKey key, out TValue value)
        {
            value = default;
            if (_capacity == 0) return false;
            int hashCode = HashCode(key);
            for (int* link = Bucket(hashCode); *link != 0; link = &_entries[*link - 1].Next)
            {
                Entry* entry = _entries + *link - 1;
                if (!Matches(entry, key, hashCode)) continue;
                value = entry->Value;
                int name = *link;
                *link = entry->Next;
                entry->Next = ~_free;
                _free = name;
                _freeCount++;
                return true;
            }
            return false;
        }

        // The next entry from a place on, which moves past it.
        internal readonly Entry* Next(ref int place)
        {
            while (place < _used)
            {
                Entry* entry = _entries + place++;
                if (entry->Next >= 0) return entry;
            }
            return null;
        }

        internal void Clear()
        {
            _used = 0;
            _free = 0;
            _freeCount = 0;
            ClearBuckets();
        }

        // Makes room for so many entries in all, and says whether that moved them.
        internal bool EnsureCapacity(int capacity)
        {
            if (capacity < 0) TrapRuntime.Trap();
            if (capacity <= _capacity) return false;
            Resize(capacity);
            return true;
        }

        // Moves the entries together into less memory, where less does.
        internal bool Trim()
        {
            if (CapacityFor(Count) >= _capacity) return false;
            int place = 0;
            int kept = 0;
            for (Entry* entry; (entry = Next(ref place)) != null;) _entries[kept++] = *entry;
            _used = kept;
            _free = 0;
            _freeCount = 0;
            Resize(kept);
            return true;
        }

        private readonly bool Matches(Entry* entry, TKey key, int hashCode) => entry->HashCode == hashCode &&
            (_comparer == null ? EqualityComparer<TKey>.Default.Equals(entry->Key, key) : _comparer.Equals(entry->Key, key));

        // The product's high bits depend on all bits of the hash code.
        private readonly int* Bucket(int hashCode) =>
            (int*)(_entries + _capacity) + (int)((uint)hashCode * 0x9E3779B1 >> BitOperations.LeadingZeroCount((uint)_capacity - 1));

        private readonly void Link(int name)
        {
            Entry* entry = _entries + name - 1;
            int* bucket = Bucket(entry->HashCode);
            entry->Next = *bucket;
            *bucket = name;
        }

        private readonly void ClearBuckets() => NativeMemory.Clear(_entries + _capacity, (nuint)_capacity * sizeof(int));

        // A power of two.
        private static int CapacityFor(int count) => 1 << 32 - BitOperations.LeadingZeroCount((uint)Math.Max(count, LeastCapacity) - 1);

        private void Resize(int capacity)
        {
            Entry* left = _entries;
            _capacity = CapacityFor(capacity);
            _entries = (Entry*)ElementMemory.Allocate(_capacity, (nuint)sizeof(Entry) + sizeof(int));
            ElementMemory.Copy(left, _entries, _used);
            NativeMemory.Free(left);
            ClearBuckets();
            for (int name = 1; name <= _used; name++)
            {
                if (_entries[name - 1].Next >= 0) Link(name);
            }
        }
    }
}
