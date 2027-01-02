// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // A part of an array, which a span takes too.
    public readonly struct ArraySegment<T>
    {
        private readonly T[] _array;
        private readonly int _offset;
        private readonly int _count;

        public ArraySegment(T[] array) : this(array, 0, array.Length) { }

        public ArraySegment(T[] array, int offset, int count)
        {
            if ((uint)offset > (uint)array.Length || (uint)count > (uint)(array.Length - offset)) TrapRuntime.Trap();
            _array = array;
            _offset = offset;
            _count = count;
        }

        public T[] Array => _array;
        public int Offset => _offset;
        public int Count => _count;
    }
}
