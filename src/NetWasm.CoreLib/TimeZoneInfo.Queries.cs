// Adapted from dotnet/runtime System.Private.CoreLib TimeZoneInfo.cs: the offset, daylight saving time, ambiguous and
// invalid time queries and the ConvertTime family, with GetCorrespondingKind. NetWasm answers the lookups they make
// (upstream's TimeZoneInfo.Cache.cs) from the zone's transitions through its transition resolver.
// Upstream commit: deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System
{
    using Runtime.InteropServices.TimeZones;

    public sealed partial class TimeZoneInfo
    {
        /// <summary>
        /// Returns an array of TimeSpan objects representing all of
        /// the possible UTC offset values for this ambiguous time.
        /// </summary>
        public TimeSpan[] GetAmbiguousTimeOffsets(DateTimeOffset dateTimeOffset)
        {
            if (!SupportsDaylightSavingTime ||
                !TryGetAmbiguousOffsets(ConvertTime(dateTimeOffset, this).DateTime, out var offsets))
            {
                throw new ArgumentException(SR.Argument_DateTimeOffsetIsNotAmbiguous, nameof(dateTimeOffset));
            }

            return offsets;
        }

        /// <summary>
        /// Returns an array of TimeSpan objects representing all of
        /// possible UTC offset values for this ambiguous time.
        /// </summary>
        public TimeSpan[] GetAmbiguousTimeOffsets(DateTime dateTime)
        {
            if (!SupportsDaylightSavingTime)
            {
                throw new ArgumentException(SR.Argument_DateTimeIsNotAmbiguous, nameof(dateTime));
            }

            DateTime adjustedTime;
            if (dateTime.Kind == DateTimeKind.Local)
            {
                adjustedTime = ConvertTime(dateTime, Local, this, TimeZoneInfoOptions.None);
            }
            else if (dateTime.Kind == DateTimeKind.Utc)
            {
                adjustedTime = ConvertTime(dateTime, s_utc, this, TimeZoneInfoOptions.None);
            }
            else
            {
                adjustedTime = dateTime;
            }

            if (!TryGetAmbiguousOffsets(adjustedTime, out var offsets))
            {
                throw new ArgumentException(SR.Argument_DateTimeIsNotAmbiguous, nameof(dateTime));
            }

            return offsets;
        }

        /// <summary>
        /// Returns the Universal Coordinated Time (UTC) Offset for the current TimeZoneInfo instance.
        /// </summary>
        public TimeSpan GetUtcOffset(DateTimeOffset dateTimeOffset) =>
            GetOffsetForUtcDate(dateTimeOffset.UtcDateTime, out _);

        /// <summary>
        /// Returns the Universal Coordinated Time (UTC) Offset for the current TimeZoneInfo instance.
        /// </summary>
        public TimeSpan GetUtcOffset(DateTime dateTime)
        {
            if (dateTime.Kind == DateTimeKind.Local)
            {
                if (GetCorrespondingKind(this) != DateTimeKind.Local)
                {
                    //
                    // normal case of converting from Local to Utc and then getting the offset from the UTC DateTime
                    //
                    DateTime adjustedTime = ConvertTime(dateTime, Local, s_utc, TimeZoneInfoOptions.NoThrowOnInvalidTime);
                    return GetOffsetForUtcDate(adjustedTime, out _);
                }

                //
                // Fall through for TimeZoneInfo.Local.GetUtcOffset(date)
                // to handle an edge case with Invalid-Times for DateTime formatting:
                //
                // Consider the invalid PST time "2007-03-11T02:00:00.0000000-08:00"
                //
                // By directly calling GetUtcOffset instead of converting to UTC and then calling GetUtcOffsetFromUtc
                // the correct invalid offset of "-08:00" is returned.  In the normal case of converting to UTC as an
                // interim-step, the invalid time is adjusted into a *valid* UTC time which causes a change in output:
                //
                // 1) invalid PST time "2007-03-11T02:00:00.0000000-08:00"
                // 2) converted to UTC "2007-03-11T10:00:00.0000000Z"
                // 3) offset returned  "2007-03-11T03:00:00.0000000-07:00"
                //
            }
            else if (dateTime.Kind == DateTimeKind.Utc)
            {
                if (GetCorrespondingKind(this) == DateTimeKind.Utc)
                {
                    return _baseUtcOffset;
                }
                else
                {
                    //
                    // passing in a UTC dateTime to a non-UTC TimeZoneInfo instance is a
                    // special Loss-Less case.
                    //
                    return GetOffsetForUtcDate(dateTime, out _);
                }
            }

            // An invalid (DST gap) local time takes the standard offset of the period after the gap.
            TryGetUtcOffset(dateTime, out TimeSpan offset);
            return offset;
        }

        /// <summary>
        /// Returns true if the time is during the ambiguous time period
        /// for the current TimeZoneInfo instance.
        /// </summary>
        public bool IsAmbiguousTime(DateTimeOffset dateTimeOffset)
        {
            if (!_supportsDaylightSavingTime)
            {
                return false;
            }

            DateTimeOffset adjustedTime = ConvertTime(dateTimeOffset, this);
            return IsAmbiguousTime(adjustedTime.DateTime);
        }

        /// <summary>
        /// Returns true if the time is during the ambiguous time period
        /// for the current TimeZoneInfo instance.
        /// </summary>
        public bool IsAmbiguousTime(DateTime dateTime)
        {
            if (!_supportsDaylightSavingTime)
            {
                return false;
            }

            DateTime adjustedTime =
                dateTime.Kind == DateTimeKind.Local ? ConvertTime(dateTime, Local, this, TimeZoneInfoOptions.NoThrowOnInvalidTime) :
                dateTime.Kind == DateTimeKind.Utc ? ConvertTime(dateTime, s_utc, this, TimeZoneInfoOptions.NoThrowOnInvalidTime) :
                dateTime;

            return IsAmbiguousLocalTime(adjustedTime);
        }

        /// <summary>
        /// Returns true if the time is during Daylight Saving time for the current TimeZoneInfo instance.
        /// </summary>
        public bool IsDaylightSavingTime(DateTimeOffset dateTimeOffset)
        {
            GetOffsetForUtcDate(dateTimeOffset.UtcDateTime, out bool isDaylightSavingTime);
            return isDaylightSavingTime;
        }

        /// <summary>
        /// Returns true if the time is during Daylight Saving time for the current TimeZoneInfo instance.
        /// </summary>
        public bool IsDaylightSavingTime(DateTime dateTime)
        {
            //
            //    dateTime.Kind is UTC, then time will be converted from UTC
            //        into current instance's timezone
            //    dateTime.Kind is Local, then time will be converted from Local
            //        into current instance's timezone
            //    dateTime.Kind is UnSpecified, then time is already in
            //        current instance's timezone
            //
            // Our DateTime handles ambiguous times, (one is in the daylight and
            // one is in standard.) If a new DateTime is constructed during ambiguous
            // time, it is defaulted to "Standard" (i.e. this will return false).
            // For Invalid times, we will return false

            if (!_supportsDaylightSavingTime)
            {
                return false;
            }

            DateTime adjustedTime;
            //
            // handle any Local/Utc special cases...
            //
            if (dateTime.Kind == DateTimeKind.Local)
            {
                adjustedTime = ConvertTime(dateTime, Local, this, TimeZoneInfoOptions.NoThrowOnInvalidTime);
            }
            else if (dateTime.Kind == DateTimeKind.Utc)
            {
                if (GetCorrespondingKind(this) == DateTimeKind.Utc)
                {
                    // simple always false case: TimeZoneInfo.Utc.IsDaylightSavingTime(dateTime, flags);
                    return false;
                }
                else
                {
                    //
                    // passing in a UTC dateTime to a non-UTC TimeZoneInfo instance is a
                    // special Loss-Less case.
                    //
                    GetOffsetForUtcDate(dateTime, out bool isDaylightSavings);
                    return isDaylightSavings;
                }
            }
            else
            {
                adjustedTime = dateTime;
            }

            return IsDaylightSavingOn(adjustedTime);
        }

        /// <summary>
        /// Returns true when dateTime falls into a "hole in time".
        /// </summary>
        public bool IsInvalidTime(DateTime dateTime)
            => (dateTime.Kind == DateTimeKind.Unspecified) || (dateTime.Kind == DateTimeKind.Local && GetCorrespondingKind(this) == DateTimeKind.Local) ?
                !TryGetUtcOffset(dateTime, out _) : false;

        /// <summary>
        /// Converts the value of a DateTime object from sourceTimeZone to destinationTimeZone.
        /// </summary>
        public static DateTimeOffset ConvertTimeBySystemTimeZoneId(DateTimeOffset dateTimeOffset, string destinationTimeZoneId) =>
            ConvertTime(dateTimeOffset, FindSystemTimeZoneById(destinationTimeZoneId));

        /// <summary>
        /// Converts the value of a DateTime object from sourceTimeZone to destinationTimeZone.
        /// </summary>
        public static DateTime ConvertTimeBySystemTimeZoneId(DateTime dateTime, string destinationTimeZoneId) =>
            ConvertTime(dateTime, FindSystemTimeZoneById(destinationTimeZoneId));

        /// <summary>
        /// Converts the value of a DateTime object from sourceTimeZone to destinationTimeZone.
        /// </summary>
        public static DateTime ConvertTimeBySystemTimeZoneId(DateTime dateTime, string sourceTimeZoneId, string destinationTimeZoneId)
        {
            if (dateTime.Kind == DateTimeKind.Local && string.Equals(sourceTimeZoneId, Local.Id, StringComparison.OrdinalIgnoreCase))
            {
                return ConvertTime(dateTime, Local, FindSystemTimeZoneById(destinationTimeZoneId), TimeZoneInfoOptions.None);
            }
            else if (dateTime.Kind == DateTimeKind.Utc && string.Equals(sourceTimeZoneId, Utc.Id, StringComparison.OrdinalIgnoreCase))
            {
                return ConvertTime(dateTime, s_utc, FindSystemTimeZoneById(destinationTimeZoneId), TimeZoneInfoOptions.None);
            }
            else
            {
                return ConvertTime(dateTime, FindSystemTimeZoneById(sourceTimeZoneId), FindSystemTimeZoneById(destinationTimeZoneId));
            }
        }

        /// <summary>
        /// Converts the value of the dateTime object from sourceTimeZone to destinationTimeZone
        /// </summary>
        public static DateTimeOffset ConvertTime(DateTimeOffset dateTimeOffset, TimeZoneInfo destinationTimeZone)
        {
            ArgumentNullException.ThrowIfNull(destinationTimeZone);

            // calculate the destination time zone offset
            DateTime utcDateTime = dateTimeOffset.UtcDateTime;
            TimeSpan destinationOffset = destinationTimeZone.GetOffsetForUtcDate(utcDateTime, out _);

            // check for overflow
            long ticks = utcDateTime.Ticks + destinationOffset.Ticks;

            return
                ticks > DateTime.MaxTicks ? DateTimeOffset.MaxValue :
                ticks < DateTime.MinTicks ? DateTimeOffset.MinValue :
                new DateTimeOffset(ticks, destinationOffset);
        }

        /// <summary>
        /// Converts the value of the dateTime object from sourceTimeZone to destinationTimeZone
        /// </summary>
        public static DateTime ConvertTime(DateTime dateTime, TimeZoneInfo destinationTimeZone)
        {
            ArgumentNullException.ThrowIfNull(destinationTimeZone);

            // Special case to give a way clearing the cache without exposing ClearCachedData()
            if (dateTime.Ticks == 0)
            {
                ClearCachedData();
            }
            TimeZoneInfo sourceTimeZone = dateTime.Kind == DateTimeKind.Utc ? s_utc : Local;
            return ConvertTime(dateTime, sourceTimeZone, destinationTimeZone, TimeZoneInfoOptions.None);
        }

        /// <summary>
        /// Converts the value of the dateTime object from sourceTimeZone to destinationTimeZone
        /// </summary>
        public static DateTime ConvertTime(DateTime dateTime, TimeZoneInfo sourceTimeZone, TimeZoneInfo destinationTimeZone) =>
            ConvertTime(dateTime, sourceTimeZone, destinationTimeZone, TimeZoneInfoOptions.None);

        private static DateTime ConvertTime(DateTime dateTime, TimeZoneInfo sourceTimeZone, TimeZoneInfo destinationTimeZone, TimeZoneInfoOptions flags)
        {
            ArgumentNullException.ThrowIfNull(sourceTimeZone);
            ArgumentNullException.ThrowIfNull(destinationTimeZone);

            DateTimeKind sourceKind = GetCorrespondingKind(sourceTimeZone);
            if (((flags & TimeZoneInfoOptions.NoThrowOnInvalidTime) == 0) && (dateTime.Kind != DateTimeKind.Unspecified) && (dateTime.Kind != sourceKind))
            {
                throw new ArgumentException(SR.Argument_ConvertMismatch, nameof(sourceTimeZone));
            }

            bool isInvalidTime = !sourceTimeZone.TryGetUtcOffset(dateTime, out TimeSpan sourceOffset);

            if (((flags & TimeZoneInfoOptions.NoThrowOnInvalidTime) == 0) && isInvalidTime)
            {
                throw new ArgumentException(SR.Argument_DateTimeIsInvalid, nameof(dateTime));
            }

            long utcTicks = dateTime.Ticks - sourceOffset.Ticks;
            if (isInvalidTime)
            {
                // This is not logical to do but we are keeping it for app compatibility reason.
                // We get here if the dateTime is invalid in the source time zone.
                // Subtract the standard offset so zones that changed their standard offset over time convert correctly.
                // Preserve the historical behavior of throwing if the computed UTC time is
                // outside the DateTime range, rather than silently clamping it later.
                utcTicks = new DateTime(utcTicks, DateTimeKind.Utc).Ticks;
            }

            DateTimeKind targetKind = GetCorrespondingKind(destinationTimeZone);

            // handle the special case of Loss-less Local->Local and UTC->UTC)
            if (dateTime.Kind != DateTimeKind.Unspecified && sourceKind != DateTimeKind.Unspecified && sourceKind == targetKind)
            {
                return dateTime;
            }

            // Use a clamped DateTime for destination offset lookup because transition-table lookups require
            // an in-range DateTime. This preserves the existing offset-selection behavior for the lookup,
            // while the final local ticks are still computed from the raw utcTicks to avoid double-clamping.
            DateTime utcForLookup = SafeCreateDateTimeFromTicks(utcTicks, DateTimeKind.Utc);
            TimeSpan destOffset = destinationTimeZone.GetOffsetForUtcDate(utcForLookup, out bool isDaylightSaving);

            // Compute the final result from raw ticks to avoid precision loss from double-clamping.
            // The intermediate UTC ticks may be outside DateTime range, but the final local ticks may be valid.
            DateTime targetConverted = SafeCreateDateTimeFromTicks(utcTicks + destOffset.Ticks);

            if (targetKind == DateTimeKind.Local)
            {
                // Because the ticks conversion between UTC and local is lossy, we need to capture whether the
                // time is in a repeated hour so that it can be passed to the DateTime constructor.
                return new DateTime(targetConverted.Ticks, DateTimeKind.Local, isDaylightSaving && destinationTimeZone.IsAmbiguousLocalTime(targetConverted));
            }
            else
            {
                return new DateTime(targetConverted.Ticks, targetKind);
            }
        }

        /// <summary>
        /// Converts the value of a DateTime object from Coordinated Universal Time (UTC) to the destinationTimeZone.
        /// </summary>
        public static DateTime ConvertTimeFromUtc(DateTime dateTime, TimeZoneInfo destinationTimeZone) =>
            ConvertTime(dateTime, s_utc, destinationTimeZone, TimeZoneInfoOptions.None);

        /// <summary>
        /// Converts the value of a DateTime object to Coordinated Universal Time (UTC).
        /// </summary>
        public static DateTime ConvertTimeToUtc(DateTime dateTime)
        {
            if (dateTime.Kind == DateTimeKind.Utc)
            {
                return dateTime;
            }
            return ConvertTime(dateTime, Local, s_utc, TimeZoneInfoOptions.None);
        }

        /// <summary>
        /// Converts the value of a DateTime object to Coordinated Universal Time (UTC).
        /// </summary>
        public static DateTime ConvertTimeToUtc(DateTime dateTime, TimeZoneInfo sourceTimeZone) =>
            ConvertTime(dateTime, sourceTimeZone, s_utc, TimeZoneInfoOptions.None);

        // We check reference equality to see if a zone is TimeZoneInfo.Local or TimeZoneInfo.Utc, which sets the Kind of
        // ConvertTime's result; a zone found by id is Unspecified even when it is the local one.
        private static DateTimeKind GetCorrespondingKind(TimeZoneInfo? timeZone) =>
            ReferenceEquals(timeZone, s_utc) ? DateTimeKind.Utc :
            ReferenceEquals(timeZone, s_local) ? DateTimeKind.Local :
            DateTimeKind.Unspecified;

        private static DateTime SafeCreateDateTimeFromTicks(long ticks, DateTimeKind kind = DateTimeKind.Unspecified)
            => (ulong)ticks <= DateTime.MaxTicks ? new DateTime(ticks, kind) : (ticks < 0 ? DateTime.MinValue : DateTime.MaxValue);

        // The offset at a UTC instant and whether it is daylight saving time.
        private TimeSpan GetOffsetForUtcDate(DateTime utcDateTime, out bool isDaylightSavingTime)
        {
            var offset = _transitions.Resolve(_definition, utcDateTime.Ticks, LocalTimeBasis.Utc);
            isDaylightSavingTime = offset.IsDaylightSavingTime;
            return new TimeSpan(offset.Ticks);
        }

        // A local time's offset, standard time preferred in an ambiguous hour unless the DateTime is its daylight half;
        // false for a time in a gap, whose offset is then the standard offset of the period after the gap.
        private bool TryGetUtcOffset(DateTime localDateTime, out TimeSpan offset)
        {
            var resolved = _transitions.Resolve(
                _definition,
                localDateTime.Ticks,
                localDateTime.IsAmbiguousDaylightSavingTime() ? LocalTimeBasis.LocalAmbiguousDaylight : LocalTimeBasis.Local);
            offset = new TimeSpan(resolved.Ticks);
            return !resolved.IsInvalid;
        }

        // Whether a local time is daylight saving time: false in an ambiguous hour or a gap, and, as on desktop .NET,
        // where the instant it names falls outside DateTime's range.
        private bool IsDaylightSavingOn(DateTime localDateTime)
        {
            var resolved = _transitions.Resolve(_definition, localDateTime.Ticks, LocalTimeBasis.Local);
            return resolved.IsDaylightSavingTime &&
                (ulong)(localDateTime.Ticks - resolved.Ticks) <= (ulong)DateTime.MaxValue.Ticks;
        }

        private bool IsAmbiguousLocalTime(DateTime localDateTime) =>
            _transitions.TryGetAmbiguousOffsets(_definition, localDateTime.Ticks, out _, out _);

        // An ambiguous local time's offsets, sorted from least to greatest as desktop .NET returns them.
        private bool TryGetAmbiguousOffsets(DateTime localDateTime, out TimeSpan[] offsets)
        {
            if (!_transitions.TryGetAmbiguousOffsets(_definition, localDateTime.Ticks, out var lower, out var higher))
            {
                offsets = [];
                return false;
            }
            offsets = [new TimeSpan(lower * TimeSpan.TicksPerSecond), new TimeSpan(higher * TimeSpan.TicksPerSecond)];
            return true;
        }
    }
}
