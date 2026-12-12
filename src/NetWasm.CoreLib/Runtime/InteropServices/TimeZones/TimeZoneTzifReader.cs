// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // Reads a TZif file (RFC 8536, version 2 or later) into a zone definition: the 64-bit data block's transitions and
    // local time types, and the footer's POSIX rule. Leap seconds and the standard/UT indicators are skipped, as
    // upstream's reader skips them. Any malformed field fails the zone loudly.
    internal sealed class TimeZoneTzifReader : ITimeZoneTzifReader
    {
        private const int HeaderLength = 44;
        private const int MaxOffsetSeconds = 24 * 60 * 60;

        public TimeZoneDefinition Read(string name, byte[] tzif)
        {
            if (name == null || tzif == null)
            {
                throw new ArgumentNullException();
            }
            var offset = 0;
            var first = ReadHeader(tzif, ref offset, name);
            if (first.Version < '2')
            {
                throw Invalid(name, "is TZif version 1, which has no 64-bit data");
            }
            offset = checked(offset + BlockLength(first, 4));
            var header = ReadHeader(tzif, ref offset, name);
            Require(tzif, offset, BlockLength(header, 8), name);

            var times = new long[header.TransitionCount];
            for (var index = 0; index < times.Length; index++)
            {
                times[index] = ReadInt64(tzif, ref offset);
                if (index > 0 && times[index] <= times[index - 1])
                {
                    throw Invalid(name, "transitions are not strictly ordered");
                }
            }
            var typeIndices = new byte[header.TransitionCount];
            for (var index = 0; index < typeIndices.Length; index++)
            {
                typeIndices[index] = tzif[offset++];
                if (typeIndices[index] >= header.TypeCount)
                {
                    throw Invalid(name, "a transition references an invalid local time type");
                }
            }
            var types = new TimeZoneLocalTimeType[header.TypeCount];
            for (var index = 0; index < types.Length; index++)
            {
                var utcOffset = ReadInt32(tzif, ref offset);
                var daylight = tzif[offset++];
                var abbreviation = tzif[offset++];
                if (utcOffset is < -MaxOffsetSeconds or > MaxOffsetSeconds || daylight > 1 ||
                    abbreviation >= header.AbbreviationCount)
                {
                    throw Invalid(name, "a local time type is invalid");
                }
                types[index] = new TimeZoneLocalTimeType(utcOffset, daylight != 0, abbreviation);
            }
            var abbreviations = Ascii(tzif, offset, header.AbbreviationCount, name);
            offset += header.AbbreviationCount + header.LeapCount * 12 + header.StandardIndicatorCount + header.UtcIndicatorCount;
            var footer = ReadFooter(tzif, offset, name);

            // The time before the first transition is the first standard type's, as upstream's
            // TZif_GetEarlyDateTransitionType chooses it.
            var initial = 0;
            while (initial < types.Length && types[initial].IsDaylightSavingTime)
            {
                initial++;
            }
            if (initial == types.Length)
            {
                initial = 0;
            }
            var transitions = new TimeZoneTransition[times.Length];
            for (var index = 0; index < transitions.Length; index++)
            {
                var type = types[typeIndices[index]];
                transitions[index] = new TimeZoneTransition(times[index], type.OffsetSeconds, type.IsDaylightSavingTime);
            }
            return new TimeZoneDefinition(
                name,
                types[initial].OffsetSeconds,
                types[initial].IsDaylightSavingTime,
                transitions,
                footer == null ? null : PosixFutureRule.Parse(footer),
                new TimeZoneTzifTables(times, typeIndices, types, abbreviations, footer));
        }

        private static Header ReadHeader(byte[] tzif, ref int offset, string name)
        {
            Require(tzif, offset, HeaderLength, name);
            if (tzif[offset] != 'T' || tzif[offset + 1] != 'Z' || tzif[offset + 2] != 'i' || tzif[offset + 3] != 'f')
            {
                throw Invalid(name, "has no TZif magic");
            }
            var version = (char)tzif[offset + 4];
            offset += 20;
            var header = new Header(
                version,
                ReadCount(tzif, ref offset, name),
                ReadCount(tzif, ref offset, name),
                ReadCount(tzif, ref offset, name),
                ReadCount(tzif, ref offset, name),
                ReadCount(tzif, ref offset, name),
                ReadCount(tzif, ref offset, name));
            if (header.TypeCount is 0 or > 256 || header.AbbreviationCount == 0)
            {
                throw Invalid(name, "has no local time types");
            }
            return header;
        }

        private static int BlockLength(Header header, int timeSize) => checked(
            header.TransitionCount * (timeSize + 1) +
            header.TypeCount * 6 +
            header.AbbreviationCount +
            header.LeapCount * (timeSize + 4) +
            header.StandardIndicatorCount +
            header.UtcIndicatorCount);

        // A version 2+ file ends with a newline-enclosed POSIX TZ string; an empty one means no rule after the table.
        private static string? ReadFooter(byte[] tzif, int offset, string name)
        {
            if (offset >= tzif.Length || tzif[offset] != '\n' || tzif[tzif.Length - 1] != '\n' || tzif.Length - offset < 2)
            {
                throw Invalid(name, "footer is malformed");
            }
            var length = tzif.Length - offset - 2;
            return length == 0 ? null : Ascii(tzif, offset + 1, length, name);
        }

        private static string Ascii(byte[] tzif, int offset, int length, string name)
        {
            var characters = new char[length];
            for (var index = 0; index < length; index++)
            {
                var value = tzif[offset + index];
                if (value > 0x7e || value == '\n')
                {
                    throw Invalid(name, "text is not ASCII");
                }
                characters[index] = (char)value;
            }
            return new string(characters);
        }

        private static int ReadCount(byte[] tzif, ref int offset, string name)
        {
            var value = ReadInt32(tzif, ref offset);
            if (value < 0)
            {
                throw Invalid(name, "has a negative count");
            }
            return value;
        }

        private static int ReadInt32(byte[] tzif, ref int offset)
        {
            var value = tzif[offset] << 24 | tzif[offset + 1] << 16 | tzif[offset + 2] << 8 | tzif[offset + 3];
            offset += 4;
            return value;
        }

        private static long ReadInt64(byte[] tzif, ref int offset)
        {
            var high = ReadInt32(tzif, ref offset);
            var low = (uint)ReadInt32(tzif, ref offset);
            return (long)high << 32 | low;
        }

        private static void Require(byte[] tzif, int offset, int count, string name)
        {
            if (offset > tzif.Length - count)
            {
                throw Invalid(name, "is truncated");
            }
        }

        private static TimeZoneAssetValidationException Invalid(string name, string reason) =>
            TimeZoneAssetCursor.Invalid("TZif file '" + name + "' " + reason);

        private readonly struct Header(
            char version,
            int utcIndicatorCount,
            int standardIndicatorCount,
            int leapCount,
            int transitionCount,
            int typeCount,
            int abbreviationCount)
        {
            internal char Version { get; } = version;

            internal int UtcIndicatorCount { get; } = utcIndicatorCount;

            internal int StandardIndicatorCount { get; } = standardIndicatorCount;

            internal int LeapCount { get; } = leapCount;

            internal int TransitionCount { get; } = transitionCount;

            internal int TypeCount { get; } = typeCount;

            internal int AbbreviationCount { get; } = abbreviationCount;
        }
    }
}
