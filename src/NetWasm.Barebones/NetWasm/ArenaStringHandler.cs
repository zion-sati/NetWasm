// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.CompilerServices;

namespace NetWasm
{
    // C# turns the interpolated string of arena.String into calls of the handler, which writes its parts into the arena.
    [InterpolatedStringHandler]
    public unsafe ref struct ArenaStringHandler
    {
        // Enough for most numbers.
        private const int ValueLength = 11;

        private ArenaText _text;

        public ArenaStringHandler(int literalLength, int formattedCount, Arena arena) =>
            _text = new ArenaText(arena.Blocks, literalLength + ValueLength * formattedCount);

        internal readonly string End() => _text.End();

        public void AppendLiteral(string value) => GrowingText.AppendText(ref _text, value);

        public void AppendFormatted<T>(T value) => GrowingText.Append(ref _text, value);
        public void AppendFormatted<T>(T value, string format) => GrowingText.Append(ref _text, value, format);

        public void AppendFormatted<T>(T value, int alignment)
        {
            int start = _text.Length;
            AppendFormatted(value);
            GrowingText.Align(ref _text, start, alignment);
        }

        public void AppendFormatted<T>(T value, int alignment, string format)
        {
            int start = _text.Length;
            AppendFormatted(value, format);
            GrowingText.Align(ref _text, start, alignment);
        }

        public void AppendFormatted(string value) => GrowingText.AppendText(ref _text, value);
        public void AppendFormatted(string value, int alignment = 0, string format = null) => AppendFormatted(value.AsSpan(), alignment);

        public void AppendFormatted(scoped ReadOnlySpan<char> value) => GrowingText.AppendText(ref _text, value);

        public void AppendFormatted(scoped ReadOnlySpan<char> value, int alignment = 0, string format = null)
        {
            int start = _text.Length;
            GrowingText.AppendText(ref _text, value);
            GrowingText.Align(ref _text, start, alignment);
        }
    }
}
