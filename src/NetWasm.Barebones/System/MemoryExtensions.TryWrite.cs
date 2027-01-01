// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System
{
    // C# turns the interpolated string into calls of the handler, which writes its parts into the span.
    public static partial class MemoryExtensions
    {
        public static bool TryWrite(this Span<char> destination,
            [InterpolatedStringHandlerArgument(nameof(destination))] ref TryWriteInterpolatedStringHandler handler, out int charsWritten) =>
            handler.End(out charsWritten);

        [InterpolatedStringHandler]
        public ref struct TryWriteInterpolatedStringHandler
        {
            private InterpolatedText<char> _text;

            public TryWriteInterpolatedStringHandler(int literalLength, int formattedCount, Span<char> destination, out bool shouldAppend) =>
                _text = new InterpolatedText<char>(destination, literalLength, out shouldAppend);

            internal readonly bool End(out int written) => _text.End(out written);

            public bool AppendLiteral(string value) => _text.AppendText(value);

            public bool AppendFormatted<T>(T value) => _text.Append(value);
            public bool AppendFormatted<T>(T value, string format) => _text.Append(value, format);

            public bool AppendFormatted<T>(T value, int alignment)
            {
                int start = _text.Length;
                return _text.Append(value) && _text.Align(start, alignment);
            }

            public bool AppendFormatted<T>(T value, int alignment, string format)
            {
                int start = _text.Length;
                return _text.Append(value, format) && _text.Align(start, alignment);
            }

            public bool AppendFormatted(string value) => _text.AppendText(value);
            public bool AppendFormatted(string value, int alignment = 0, string format = null) => AppendFormatted(value.AsSpan(), alignment);

            public bool AppendFormatted(scoped ReadOnlySpan<char> value) => _text.AppendText(value);

            public bool AppendFormatted(scoped ReadOnlySpan<char> value, int alignment = 0, string format = null)
            {
                int start = _text.Length;
                return _text.AppendText(value) && _text.Align(start, alignment);
            }
        }
    }
}
