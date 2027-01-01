// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System
{
    // The parts of an interpolated string, written one after another into the program's own memory. Every part of a program's strings
    // calls it, so it stays out of line.
    internal ref struct InterpolatedText<TChar>
    {
        private readonly Span<TChar> _destination;
        private int _length;
        private bool _fits;

        // Each character of the constant parts takes at least one TChar.
        internal InterpolatedText(Span<TChar> destination, int literalLength, out bool fits)
        {
            _destination = destination;
            _length = 0;
            _fits = fits = literalLength <= destination.Length;
        }

        internal readonly bool End(out int written)
        {
            written = _fits ? _length : 0;
            return _fits;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool Append<T>(T value) => Append(ValueText.TryWrite(value, _destination.Slice(_length), out var written), written);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool Append<T>(T value, ReadOnlySpan<char> format) =>
            Append(ValueText.TryWrite(value, _destination.Slice(_length), out var written, format), written);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool AppendText(scoped ReadOnlySpan<char> text) =>
            Append(ValueText.TryWriteText(text, _destination.Slice(_length), out var written), written);

        internal bool AppendEncoded(scoped ReadOnlySpan<TChar> text) =>
            Append(text.TryCopyTo(_destination.Slice(_length)), text.Length);

        // A positive alignment puts the spaces before the text, and a negative one after it.
        internal bool Align(int start, int alignment)
        {
            if (!_fits) return false;
            int length = _length - start;
            int padding = Math.Abs(alignment) - length;
            if (padding <= 0) return true;
            if (padding > _destination.Length - _length) return Append(false, 0);
            var text = _destination.Slice(start, length + padding);
            if (alignment > 0) text.Slice(0, length).CopyTo(text.Slice(padding));
            text.Slice(alignment > 0 ? 0 : length, padding).Fill(Number.Character<TChar>(' '));
            return Append(true, padding);
        }

        internal readonly int Length => _length;

        private bool Append(bool fits, int written)
        {
            if (fits) _length += written;
            return _fits = fits;
        }
    }
}
