// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// NetWasm deviation: the formats that no culture changes are apart, so that a library without cultures can share them.
// NetWasm adaptation: TryFormatO takes the local time zone's offset from TimeZoneInfo.GetLocalUtcOffset.

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace System
{
    internal static partial class DateTimeFormat
    {
        internal const int MaxSecondsFractionDigits = 7;
        internal const long NullOffset = long.MinValue;

        private const int FormatOMinLength = 27, FormatOMaxLength = 33;
        private const int FormatInvariantGMinLength = 19, FormatInvariantGMaxLength = 26;
        internal const int FormatRLength = 29;
        private const int FormatSLength = 19;
        private const int FormatuLength = 20;

        //   012345678901234567890123456789012
        //   ---------------------------------
        //   05:30:45.7680000
        internal static unsafe bool TryFormatTimeOnlyO<TChar>(TimeOnly value, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < 16)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = 16;
            value.ToDateTime().GetTimePrecise(out int hour, out int minute, out int second, out int fraction);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteTwoDigits((uint)hour, dest);
                dest[2] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 3);
                dest[5] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 6);
                dest[8] = TChar.CastFrom('.');
                Number.WriteDigits((uint)fraction, dest + 9, 7);
            }

            return true;
        }

        //   012345678901234567890123456789012
        //   ---------------------------------
        //   05:30:45
        internal static unsafe bool TryFormatTimeOnlyR<TChar>(TimeOnly value, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < 8)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = 8;
            value.ToDateTime().GetTime(out int hour, out int minute, out int second);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteTwoDigits((uint)hour, dest);
                dest[2] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 3);
                dest[5] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 6);
            }

            return true;
        }

        // Roundtrippable format. One of
        //   012345678901234567890123456789012
        //   ---------------------------------
        //   2017-06-12
        internal static unsafe bool TryFormatDateOnlyO<TChar>(DateOnly value, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < 10)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = 10;
            (int year, int month, int day) = value;

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteFourDigits((uint)year, dest);
                dest[4] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)month, dest + 5);
                dest[7] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)day, dest + 8);
            }

            return true;
        }

        // Rfc1123
        //   01234567890123456789012345678
        //   -----------------------------
        //   Tue, 03 Jan 2017
        internal static unsafe bool TryFormatDateOnlyR<TChar>(DateOnly value, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < 16)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = 16;
            (int year, int month, int day) = value;

            string dayAbbrev = s_invariantAbbreviatedDayNames[(int)value.DayOfWeek];
            Debug.Assert(dayAbbrev.Length == 3);

            string monthAbbrev = s_invariantAbbreviatedMonthNames[month - 1];
            Debug.Assert(monthAbbrev.Length == 3);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                char c = dayAbbrev[2]; // remove bounds checks on remaining dayAbbrev accesses
                dest[0] = TChar.CastFrom(dayAbbrev[0]);
                dest[1] = TChar.CastFrom(dayAbbrev[1]);
                dest[2] = TChar.CastFrom(c);
                dest[3] = TChar.CastFrom(',');
                dest[4] = TChar.CastFrom(' ');
                Number.WriteTwoDigits((uint)day, dest + 5);
                dest[7] = TChar.CastFrom(' ');
                c = monthAbbrev[2]; // remove bounds checks on remaining monthAbbrev accesses
                dest[8] = TChar.CastFrom(monthAbbrev[0]);
                dest[9] = TChar.CastFrom(monthAbbrev[1]);
                dest[10] = TChar.CastFrom(c);
                dest[11] = TChar.CastFrom(' ');
                Number.WriteFourDigits((uint)year, dest + 12);
            }

            return true;
        }

        // Roundtrippable format. One of
        //   012345678901234567890123456789012
        //   ---------------------------------
        //   2017-06-12T05:30:45.7680000-07:00
        //   2017-06-12T05:30:45.7680000Z           (Z is short for "+00:00" but also distinguishes DateTimeKind.Utc from DateTimeKind.Local)
        //   2017-06-12T05:30:45.7680000            (interpreted as local time wrt to current time zone)
        internal static unsafe bool TryFormatO<TChar>(DateTime dateTime, TimeSpan offset, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            int charsRequired = FormatOMinLength;
            DateTimeKind kind = DateTimeKind.Local;

            if (offset.Ticks == NullOffset)
            {
                kind = dateTime.Kind;
                if (kind == DateTimeKind.Local)
                {
                    offset = TimeZoneInfo.GetLocalUtcOffset(dateTime, TimeZoneInfoOptions.NoThrowOnInvalidTime);
                    charsRequired += 6;
                }
                else if (kind == DateTimeKind.Utc)
                {
                    charsRequired++;
                }
            }
            else
            {
                charsRequired += 6;
            }

            if (destination.Length < charsRequired)
            {
                charsWritten = 0;
                return false;
            }
            charsWritten = charsRequired;

            dateTime.GetDate(out int year, out int month, out int day);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteFourDigits((uint)year, dest);
                dest[4] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)month, dest + 5);
                dest[7] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)day, dest + 8);
                dest[10] = TChar.CastFrom('T');
                dateTime.GetTimePrecise(out int hour, out int minute, out int second, out int tick);
                Number.WriteTwoDigits((uint)hour, dest + 11);
                dest[13] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 14);
                dest[16] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 17);
                dest[19] = TChar.CastFrom('.');
                Number.WriteDigits((uint)tick, dest + 20, 7);

                if (kind == DateTimeKind.Local)
                {
                    int offsetTotalMinutes = (int)(offset.Ticks / TimeSpan.TicksPerMinute);

                    char sign = '+';
                    if (offsetTotalMinutes < 0)
                    {
                        sign = '-';
                        offsetTotalMinutes = -offsetTotalMinutes;
                    }

                    (int offsetHours, int offsetMinutes) = Math.DivRem(offsetTotalMinutes, 60);

                    dest[27] = TChar.CastFrom(sign);
                    Number.WriteTwoDigits((uint)offsetHours, dest + 28);
                    dest[30] = TChar.CastFrom(':');
                    Number.WriteTwoDigits((uint)offsetMinutes, dest + 31);
                }
                else if (kind == DateTimeKind.Utc)
                {
                    dest[27] = TChar.CastFrom('Z');
                }
            }

            return true;
        }

        // Sortable format. Offset and Kind are ignored.
        //   012345678901234567890123456789012
        //   ---------------------------------
        //   2017-06-12T05:30:45
        internal static unsafe bool TryFormatS<TChar>(DateTime dateTime, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < FormatSLength)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = FormatSLength;

            dateTime.GetDate(out int year, out int month, out int day);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteFourDigits((uint)year, dest);
                dest[4] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)month, dest + 5);
                dest[7] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)day, dest + 8);
                dest[10] = TChar.CastFrom('T');
                dateTime.GetTime(out int hour, out int minute, out int second);
                Number.WriteTwoDigits((uint)hour, dest + 11);
                dest[13] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 14);
                dest[16] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 17);
            }

            return true;
        }

        // Sortable universal format. Kind is ignored.
        //   012345678901234567890123456789012
        //   ---------------------------------
        //   2017-06-12 05:30:45Z
        internal static unsafe bool TryFormatu<TChar>(DateTime dateTime, TimeSpan offset, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < FormatuLength)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = FormatuLength;

            if (offset.Ticks != NullOffset)
            {
                dateTime -= offset;
            }

            dateTime.GetDate(out int year, out int month, out int day);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteFourDigits((uint)year, dest);
                dest[4] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)month, dest + 5);
                dest[7] = TChar.CastFrom('-');
                Number.WriteTwoDigits((uint)day, dest + 8);
                dest[10] = TChar.CastFrom(' ');
                dateTime.GetTime(out int hour, out int minute, out int second);
                Number.WriteTwoDigits((uint)hour, dest + 11);
                dest[13] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 14);
                dest[16] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 17);
                dest[19] = TChar.CastFrom('Z');
            }

            return true;
        }

        // Rfc1123
        //   01234567890123456789012345678
        //   -----------------------------
        //   Tue, 03 Jan 2017 08:08:05 GMT
        internal static unsafe bool TryFormatR<TChar>(DateTime dateTime, TimeSpan offset, Span<TChar> destination, out int charsWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            if (destination.Length < FormatRLength)
            {
                charsWritten = 0;
                return false;
            }

            charsWritten = FormatRLength;

            if (offset.Ticks != NullOffset)
            {
                // Convert to UTC invariants.
                dateTime -= offset;
            }

            dateTime.GetDate(out int year, out int month, out int day);

            string dayAbbrev = s_invariantAbbreviatedDayNames[(int)dateTime.DayOfWeek];
            Debug.Assert(dayAbbrev.Length == 3);

            string monthAbbrev = s_invariantAbbreviatedMonthNames[month - 1];
            Debug.Assert(monthAbbrev.Length == 3);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                char c = dayAbbrev[2]; // remove bounds checks on remaining dayAbbrev accesses
                dest[0] = TChar.CastFrom(dayAbbrev[0]);
                dest[1] = TChar.CastFrom(dayAbbrev[1]);
                dest[2] = TChar.CastFrom(c);
                dest[3] = TChar.CastFrom(',');
                dest[4] = TChar.CastFrom(' ');
                Number.WriteTwoDigits((uint)day, dest + 5);
                dest[7] = TChar.CastFrom(' ');
                c = monthAbbrev[2]; // remove bounds checks on remaining monthAbbrev accesses
                dest[8] = TChar.CastFrom(monthAbbrev[0]);
                dest[9] = TChar.CastFrom(monthAbbrev[1]);
                dest[10] = TChar.CastFrom(c);
                dest[11] = TChar.CastFrom(' ');
                Number.WriteFourDigits((uint)year, dest + 12);
                dest[16] = TChar.CastFrom(' ');
                dateTime.GetTime(out int hour, out int minute, out int second);
                Number.WriteTwoDigits((uint)hour, dest + 17);
                dest[19] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 20);
                dest[22] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 23);
                dest[25] = TChar.CastFrom(' ');
                dest[26] = TChar.CastFrom('G');
                dest[27] = TChar.CastFrom('M');
                dest[28] = TChar.CastFrom('T');
            }

            return true;
        }

        // 'G' format for DateTime when using the invariant culture
        //    0123456789012345678
        //    ---------------------------------
        //    05/25/2017 10:30:15
        //
        //  Also default "" format for DateTimeOffset when using the invariant culture
        //    01234567890123456789012345
        //    --------------------------
        //    05/25/2017 10:30:15 -08:00
        internal static unsafe bool TryFormatInvariantG<TChar>(DateTime value, TimeSpan offset, Span<TChar> destination, out int bytesWritten) where TChar : unmanaged, IUtfChar<TChar>
        {
            int bytesRequired = FormatInvariantGMinLength;
            if (offset.Ticks != NullOffset)
            {
                bytesRequired += 7; // Space['+'|'-']hh:mm
            }

            if (destination.Length < bytesRequired)
            {
                bytesWritten = 0;
                return false;
            }

            bytesWritten = bytesRequired;

            value.GetDate(out int year, out int month, out int day);

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                Number.WriteTwoDigits((uint)month, dest);
                dest[2] = TChar.CastFrom('/');
                Number.WriteTwoDigits((uint)day, dest + 3);
                dest[5] = TChar.CastFrom('/');
                Number.WriteFourDigits((uint)year, dest + 6);
                dest[10] = TChar.CastFrom(' ');

                value.GetTime(out int hour, out int minute, out int second);
                Number.WriteTwoDigits((uint)hour, dest + 11);
                dest[13] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minute, dest + 14);
                dest[16] = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)second, dest + 17);

                if (offset.Ticks != NullOffset)
                {
                    int offsetMinutes = (int)(offset.Ticks / TimeSpan.TicksPerMinute);
                    TChar sign = TChar.CastFrom('+');
                    if (offsetMinutes < 0)
                    {
                        sign = TChar.CastFrom('-');
                        offsetMinutes = -offsetMinutes;
                    }
                    (int offsetHours, offsetMinutes) = Math.DivRem(offsetMinutes, 60);

                    dest[19] = TChar.CastFrom(' ');
                    dest[20] = sign;
                    Number.WriteTwoDigits((uint)offsetHours, dest + 21);
                    dest[23] = TChar.CastFrom(':');
                    Number.WriteTwoDigits((uint)offsetMinutes, dest + 24);
                }
            }

            return true;
        }
    }
}
