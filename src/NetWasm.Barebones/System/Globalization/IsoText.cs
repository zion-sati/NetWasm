// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Globalization
{
    // Reads dates and times as ISO 8601 writes them, such as 2017-06-12T05:30:45.768-07:00. .NET reads all that this reads, to the
    // same value.
    internal ref struct IsoText
    {
        private readonly ReadOnlySpan<char> _text;
        private int _position;

        internal IsoText(ReadOnlySpan<char> text)
        {
            this = default;
            _text = text;
        }

        // What was read: the date and the time together, and the offset that followed them.
        internal long Ticks { get; private set; }
        internal long OffsetTicks { get; private set; }
        internal IsoOffset Offset { get; private set; }

        internal readonly bool IsAtEnd => _position == _text.Length;

        // 2017-06-12
        internal bool ReadDate()
        {
            int year = ReadNumber(4);
            if (!Read('-')) return false;
            int month = ReadNumber(2);
            if (!Read('-')) return false;
            if (!DateTime.TryCreate(year, month, ReadNumber(2), 0, 0, 0, 0, out DateTime date)) return false;
            Ticks = date.Ticks;
            return true;
        }

        // 2017-06-12, or with a time after a T or a space.
        internal bool ReadDateAndTime() =>
            ReadDate() && (IsAtEnd || (Read('T') || Read(' ')) && ReadTime()) && Ticks <= DateTime.MaxTicks;

        // 05:30, 05:30:45 or 05:30:45.768. 24:00 is the end of the day.
        internal bool ReadTime()
        {
            int hour = ReadNumber(2);
            if (!Read(':')) return false;
            int minute = ReadNumber(2), second = 0;
            long fraction = 0;
            if (Read(':'))
            {
                second = ReadNumber(2);
                if (Read('.') && (fraction = ReadFraction()) < 0) return false;
            }
            if ((uint)hour > 24 || (uint)minute > 59 || (uint)second > 59) return false;
            long ticks = ((hour * 60 + minute) * 60 + second) * TimeSpan.TicksPerSecond + fraction;
            Ticks += ticks;
            return hour < 24 || ticks == TimeSpan.TicksPerDay;
        }

        // Z, +07:00 or nothing, and then the end.
        internal bool ReadOffset()
        {
            if (IsAtEnd) return true;
            if (Read('Z'))
            {
                Offset = IsoOffset.Utc;
                return IsAtEnd;
            }
            bool negative = Read('-');
            if (!negative && !Read('+')) return false;
            int hours = ReadNumber(2);
            if (!Read(':')) return false;
            int minutes = ReadNumber(2);
            if ((uint)hours > 14 || (uint)minutes > 59 || hours * 60 + minutes > 14 * 60) return false;
            long ticks = (hours * 60 + minutes) * TimeSpan.TicksPerMinute;
            Offset = IsoOffset.Given;
            OffsetTicks = negative ? -ticks : ticks;
            return IsAtEnd;
        }

        // Any number of digits in ticks, as .NET reads and rounds them, or -1 without one.
        private long ReadFraction()
        {
            double value = 0, digitValue = 0.1;
            int start = _position;
            for (int digit; (digit = ReadNumber(1)) >= 0; digitValue *= 0.1) value += digit * digitValue;
            return _position == start ? -1 : (long)Math.Round(value * TimeSpan.TicksPerSecond);
        }

        // -1 when the next characters are not that many digits.
        private int ReadNumber(int digits)
        {
            if (digits > _text.Length - _position) return -1;
            int value = 0;
            for (int end = _position + digits; _position < end; _position++)
            {
                uint digit = _text[_position] - (uint)'0';
                if (digit > 9) return -1;
                value = value * 10 + (int)digit;
            }
            return value;
        }

        private bool Read(char character)
        {
            if (IsAtEnd || _text[_position] != character) return false;
            _position++;
            return true;
        }
    }

    internal enum IsoOffset { None, Utc, Given }
}
