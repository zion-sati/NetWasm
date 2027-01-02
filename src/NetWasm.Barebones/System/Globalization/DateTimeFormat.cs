// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace System
{
    // The text of dates and times that no culture changes. A pattern or the letter of a culture's format stops the program.
    internal static unsafe partial class DateTimeFormat
    {
        private static AbbreviatedDayNames s_invariantAbbreviatedDayNames => default;
        private static AbbreviatedMonthNames s_invariantAbbreviatedMonthNames => default;

        internal static bool TryFormat<TChar>(DateTime value, TimeSpan offset, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
            where TChar : unmanaged, IUtfChar<TChar> => Letter(format) switch
            {
                '\0' => TryFormatInvariantG(value, offset, destination, out written),
                'G' => TryFormatInvariantG(value, new TimeSpan(NullOffset), destination, out written),
                'o' or 'O' => TryFormatO(value, offset, destination, out written),
                's' => TryFormatS(value, destination, out written),
                'u' => TryFormatu(value, offset, destination, out written),
                'r' or 'R' => TryFormatR(value, offset, destination, out written),
                _ => throw new FormatException(),
            };

        internal static bool TryFormat<TChar>(DateOnly value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
            where TChar : unmanaged, IUtfChar<TChar> => Letter(format) switch
            {
                '\0' or 'd' => TryFormatDateOnlyShort(value, destination, out written),
                'o' or 'O' => TryFormatDateOnlyO(value, destination, out written),
                'r' or 'R' => TryFormatDateOnlyR(value, destination, out written),
                _ => throw new FormatException(),
            };

        internal static bool TryFormat<TChar>(TimeOnly value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
            where TChar : unmanaged, IUtfChar<TChar> => Letter(format) switch
            {
                '\0' or 't' => TryFormatTimeOnlyShort(value, destination, out written),
                'o' or 'O' => TryFormatTimeOnlyO(value, destination, out written),
                'r' or 'R' => TryFormatTimeOnlyR(value, destination, out written),
                _ => throw new FormatException(),
            };

        // 0 without a format, and for a pattern a letter that no format has.
        internal static char Letter(ReadOnlySpan<char> format) => format.Length switch { 0 => '\0', 1 => format[0], _ => '?' };

        // 06/12/2017
        internal static bool TryFormatDateOnlyShort<TChar>(DateOnly value, Span<TChar> destination, out int written)
            where TChar : unmanaged, IUtfChar<TChar>
        {
            written = 0;
            if (destination.Length < 10) return false;
            (int year, int month, int day) = value;
            fixed (TChar* text = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteTwoDigits((uint)month, text);
                text[2] = TChar.CastFrom('/');
                Number.WriteTwoDigits((uint)day, text + 3);
                text[5] = TChar.CastFrom('/');
                Number.WriteFourDigits((uint)year, text + 6);
            }
            written = 10;
            return true;
        }

        // 05:30
        internal static bool TryFormatTimeOnlyShort<TChar>(TimeOnly value, Span<TChar> destination, out int written)
            where TChar : unmanaged, IUtfChar<TChar>
        {
            written = 0;
            if (destination.Length < 5) return false;
            fixed (TChar* text = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteTwoDigits((uint)value.Hour, text);
                text[2] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)value.Minute, text + 3);
            }
            written = 5;
            return true;
        }

        private readonly struct AbbreviatedDayNames
        {
            internal string this[int day] => day switch { 0 => "Sun", 1 => "Mon", 2 => "Tue", 3 => "Wed", 4 => "Thu", 5 => "Fri", _ => "Sat" };
        }

        private readonly struct AbbreviatedMonthNames
        {
            internal string this[int month] => month switch
            {
                0 => "Jan",
                1 => "Feb",
                2 => "Mar",
                3 => "Apr",
                4 => "May",
                5 => "Jun",
                6 => "Jul",
                7 => "Aug",
                8 => "Sep",
                9 => "Oct",
                10 => "Nov",
                _ => "Dec",
            };
        }
    }
}
