// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// NetWasm deviation: the standard formats are apart, so that a library without cultures can share them.

using System.Buffers.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace System.Globalization
{
    internal static partial class TimeSpanFormat
    {
        internal enum StandardFormat
        {
            C,
            G,
            g
        }

        internal static unsafe bool TryFormatStandard<TChar>(TimeSpan value, StandardFormat format, ReadOnlySpan<TChar> decimalSeparator, Span<TChar> destination, out int written) where TChar : unmanaged, IUtfChar<TChar>
        {
            Debug.Assert(format == StandardFormat.C || format == StandardFormat.G || format == StandardFormat.g);

            // First, calculate how large an output buffer is needed to hold the entire output.
            int requiredOutputLength = 8; // start with "hh:mm:ss" and adjust as necessary

            uint fraction;
            ulong totalSecondsRemaining;
            {
                // Turn this into a non-negative TimeSpan if possible.
                long ticks = value.Ticks;
                if (ticks < 0)
                {
                    requiredOutputLength = 9; // requiredOutputLength + 1 for the leading '-' sign
                    ticks = -ticks;
                    if (ticks < 0)
                    {
                        Debug.Assert(ticks == long.MinValue /* -9223372036854775808 */);

                        // We computed these ahead of time; they're straight from the decimal representation of Int64.MinValue.
                        fraction = 4775808;
                        totalSecondsRemaining = 922337203685;
                        goto AfterComputeFraction;
                    }
                }

                ulong fraction64;
                (totalSecondsRemaining, fraction64) = Math.DivRem((ulong)ticks, TimeSpan.TicksPerSecond);
                fraction = (uint)fraction64;
            }

        AfterComputeFraction:
            // Only write out the fraction if it's non-zero, and in that
            // case write out the entire fraction (all digits).
            Debug.Assert(fraction < 10_000_000);
            int fractionDigits = 0;
            switch (format)
            {
                case StandardFormat.C:
                    // "c": Write out a fraction only if it's non-zero, and write out all 7 digits of it.
                    if (fraction != 0)
                    {
                        Debug.Assert(decimalSeparator.IsEmpty);
                        fractionDigits = DateTimeFormat.MaxSecondsFractionDigits;
                        requiredOutputLength += fractionDigits + 1; // digits plus leading decimal separator
                    }
                    break;

                case StandardFormat.G:
                    // "G": Write out a fraction regardless of whether it's 0, and write out all 7 digits of it.
                    fractionDigits = DateTimeFormat.MaxSecondsFractionDigits;
                    requiredOutputLength += fractionDigits;
                    requiredOutputLength += decimalSeparator.Length;
                    break;

                default:
                    // "g": Write out a fraction only if it's non-zero, and write out only the most significant digits.
                    Debug.Assert(format == StandardFormat.g);
                    if (fraction != 0)
                    {
                        fractionDigits = DateTimeFormat.MaxSecondsFractionDigits - FormattingHelpers.CountDecimalTrailingZeros(fraction, out fraction);
                        requiredOutputLength += fractionDigits;
                        requiredOutputLength += decimalSeparator.Length;
                    }
                    break;
            }

            ulong totalMinutesRemaining = 0, seconds = 0;
            if (totalSecondsRemaining > 0)
            {
                // Only compute minutes if the TimeSpan has an absolute value of >= 1 minute.
                (totalMinutesRemaining, seconds) = Math.DivRem(totalSecondsRemaining, 60 /* seconds per minute */);
                Debug.Assert(seconds < 60);
            }

            ulong totalHoursRemaining = 0, minutes = 0;
            if (totalMinutesRemaining > 0)
            {
                // Only compute hours if the TimeSpan has an absolute value of >= 1 hour.
                (totalHoursRemaining, minutes) = Math.DivRem(totalMinutesRemaining, 60 /* minutes per hour */);
                Debug.Assert(minutes < 60);
            }

            // At this point, we can switch over to 32-bit DivRem since the data has shrunk far enough.
            Debug.Assert(totalHoursRemaining <= uint.MaxValue);

            uint days = 0, hours = 0;
            if (totalHoursRemaining > 0)
            {
                // Only compute days if the TimeSpan has an absolute value of >= 1 day.
                (days, hours) = Math.DivRem((uint)totalHoursRemaining, 24 /* hours per day */);
                Debug.Assert(hours < 24);
            }

            int hourDigits = 2;
            if (format == StandardFormat.g && hours < 10)
            {
                // "g": Only writing a one-digit hour, rather than expected two-digit hour
                hourDigits = 1;
                requiredOutputLength--;
            }

            int dayDigits = 0;
            if (days > 0)
            {
                dayDigits = FormattingHelpers.CountDigits(days);
                Debug.Assert(dayDigits <= 8);
                requiredOutputLength += dayDigits + 1; // for the leading "d."
            }
            else if (format == StandardFormat.G)
            {
                // "G": has a leading "0:" if days is 0
                requiredOutputLength += 2;
                dayDigits = 1;
            }

            if (destination.Length < requiredOutputLength)
            {
                written = 0;
                return false;
            }

            fixed (TChar* dest = &MemoryMarshal.GetReference(destination))
            {
                TChar* p = dest;

                // Write leading '-' if necessary
                if (value.Ticks < 0)
                {
                    *p++ = TChar.CastFrom('-');
                }

                // Write day and separator, if necessary
                if (dayDigits != 0)
                {
                    Number.WriteDigits(days, p, dayDigits);
                    p += dayDigits;
                    *p++ = TChar.CastFrom(format == StandardFormat.C ? '.' : ':');
                }

                // Write "[h]h:mm:ss
                Debug.Assert(hourDigits == 1 || hourDigits == 2);
                if (hourDigits == 2)
                {
                    Number.WriteTwoDigits(hours, p);
                    p += 2;
                }
                else
                {
                    *p++ = TChar.CastFrom('0' + hours);
                }
                *p++ = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)minutes, p);
                p += 2;
                *p++ = TChar.CastFrom(':');
                Number.WriteTwoDigits((uint)seconds, p);
                p += 2;

                // Write fraction and separator, if necessary
                if (fractionDigits != 0)
                {
                    if (format == StandardFormat.C)
                    {
                        *p++ = TChar.CastFrom('.');
                    }
                    else if (decimalSeparator.Length == 1)
                    {
                        *p++ = decimalSeparator[0];
                    }
                    else
                    {
                        decimalSeparator.CopyTo(new Span<TChar>(p, decimalSeparator.Length));
                        p += decimalSeparator.Length;
                    }

                    Number.WriteDigits(fraction, p, fractionDigits);
                    p += fractionDigits;
                }

                Debug.Assert(p - dest == requiredOutputLength);
            }

            written = requiredOutputLength;
            return true;
        }
    }
}
