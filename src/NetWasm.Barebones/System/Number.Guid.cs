// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // What Guid asks of Number.
    internal static partial class Number
    {
        internal enum ParsingStatus { OK, Failed }

        internal readonly struct HexParser<TInteger> { }

        internal static ParsingStatus TryParseBinaryIntegerHexOrBinaryNumberStyle<TChar, TInteger, TParser>(ReadOnlySpan<TChar> value,
            NumberStyles styles, out uint result, out int elementsConsumed)
        {
            bool valid = TryParse(value, styles, 0, 0, uint.MaxValue, out ulong parsed);
            result = (uint)parsed;
            elementsConsumed = value.Length;
            return valid ? ParsingStatus.OK : ParsingStatus.Failed;
        }

        internal static ReadOnlySpan<TChar> SpanTrim<TChar>(ReadOnlySpan<TChar> span)
        {
            int start = 0;
            while (IsWhite(At(span, start))) start++;
            int end = span.Length;
            while (end > start && IsWhite(At(span, end - 1))) end--;
            return span[start..end];
        }
    }
}
