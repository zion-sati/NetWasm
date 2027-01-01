// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // The characters of a number, one after another, as UTF-16 or UTF-8.
    internal ref struct NumberText<TChar>
    {
        private readonly Span<TChar> _destination;
        private int _length;

        internal NumberText(Span<TChar> destination)
        {
            _destination = destination;
            _length = 0;
        }

        internal readonly bool Fits => _length <= _destination.Length;

        // What doesn't fit counts too, so that End() says so.
        internal void Write(int character)
        {
            if (_length < _destination.Length) _destination[_length] = Number.Character<TChar>(character);
            _length++;
        }

        internal readonly bool End(out int written)
        {
            written = Fits ? _length : 0;
            return Fits;
        }
    }
}
