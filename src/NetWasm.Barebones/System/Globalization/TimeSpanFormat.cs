// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Globalization
{
    internal static partial class TimeSpanFormat
    {
        internal static bool TryFormat<TChar>(TimeSpan value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
            where TChar : unmanaged, IUtfChar<TChar>
        {
            StandardFormat standard = DateTimeFormat.Letter(format) switch
            {
                '\0' or 'c' or 't' or 'T' => StandardFormat.C,
                'g' => StandardFormat.g,
                'G' => StandardFormat.G,
                _ => throw new FormatException(),
            };
            TChar point = TChar.CastFrom('.');
            return TryFormatStandard(value, standard, standard == StandardFormat.C ? default : new ReadOnlySpan<TChar>(in point), destination, out written);
        }
    }
}
