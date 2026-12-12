// Adapted from dotnet/runtime System.Private.CoreLib TimeZoneInfo.
// Upstream commit: deae2e32bf0e018e09d64597b7c59b62b73bb3ce.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System
{
    using Collections.Generic;
    using Collections.ObjectModel;
    using Diagnostics.CodeAnalysis;
    using IO;
    using Runtime.InteropServices;
    using Runtime.InteropServices.TimeZones;
    using Security;

    /// <summary>
    /// Provides the selected, reflection-free time-zone data exposed by the
    /// NetWasm timezone asset.
    /// </summary>
    [Serializable]
    [Runtime.CompilerServices.TypeForwardedFrom("System.Core, Version=3.5.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public sealed partial class TimeZoneInfo : IEquatable<TimeZoneInfo?>
    {
        private enum TimeZoneInfoResult
        {
            Success = 0,
            TimeZoneNotFoundException = 1,
            InvalidTimeZoneException = 2,
            SecurityException = 3
        }

        private const string UtcId = "UTC";
        private const int MaxKeyLength = 255;
        private const string InvariantUtcStandardDisplayName = "Coordinated Universal Time";

        private static readonly ITimeZoneTransitionResolver s_transitionResolver = new TimeZoneTransitionResolver();
        private static readonly TimeZoneInfo s_utc = CreateUtc();
        private static readonly TransitionTime s_daylightRuleMarker =
            TransitionTime.CreateFixedDateRule(
                DateTime.MinValue.AddMilliseconds(2),
                1,
                1);
        private static TimeZoneInfo? s_local;
        private static TimeZoneCatalog? s_catalog;

        private readonly string _id;
        private string? _displayName;
        private string? _standardDisplayName;
        private string? _daylightDisplayName;
        private readonly string? _standardAbbrevName;
        private readonly string? _daylightAbbrevName;
        private readonly TimeSpan _baseUtcOffset;
        private readonly TimeZoneDefinition _definition;
        private readonly ITimeZoneTransitionResolver _transitions;
        // The zone's adjustment rules as desktop .NET keeps them: one per TZif transition period and the footer's rule,
        // generated from _tzif on first use.
        private AdjustmentRule[]? _adjustmentRules;
        private TimeZoneTzifTables? _tzif;
        private readonly bool _supportsDaylightSavingTime;
        private readonly bool _hasIanaId;

        // A zone of the time zone asset, read from its TZif file as desktop .NET reads a zoneinfo file: the base offset
        // and abbreviations in effect when it was read (TimeZoneInfoTzifReader), and daylight saving time support wherever
        // the file has transitions. UTC's aliases (Etc/UTC, Zulu and the rest) are UTC under their own id.
        private TimeZoneInfo(
            string id,
            TimeZoneDefinition definition,
            ITimeZoneTransitionResolver transitions)
        {
            _id = id ?? throw new ArgumentNullException();
            _definition = definition ?? throw new ArgumentNullException();
            _transitions = transitions ?? throw new ArgumentNullException();
            _hasIanaId = true;
            if (IsUtcAlias(id))
            {
                _adjustmentRules = [];
                return;
            }

            var tzif = definition.Tables ?? throw new ArgumentNullException();
            _baseUtcOffset = new TimeSpan(definition.BaseUtcOffsetSeconds * TimeSpan.TicksPerSecond);
            _standardAbbrevName = definition.StandardAbbreviation;
            _daylightAbbrevName = definition.DaylightAbbreviation;
            _tzif = tzif;
            _supportsDaylightSavingTime = tzif.TransitionTimes.Length != 0;
        }

        // UTC, or a local zone that is UTC: no rules, and UTC's names.
        private TimeZoneInfo(TimeZoneDefinition definition, ITimeZoneTransitionResolver transitions)
        {
            _id = UtcId;
            _definition = definition;
            _transitions = transitions;
            _hasIanaId = true;
            _standardDisplayName = InvariantUtcStandardDisplayName;
            _daylightDisplayName = InvariantUtcStandardDisplayName;
            _displayName = "(UTC) " + InvariantUtcStandardDisplayName;
        }

        public string Id => _id;

        public string DisplayName => _displayName ??= PopulateDisplayName();

        public string StandardName => _standardDisplayName ??= PopulateStandardDisplayName();

        public string DaylightName => _daylightDisplayName ??= PopulateDaylightDisplayName();

        public TimeSpan BaseUtcOffset => _baseUtcOffset;

        public bool SupportsDaylightSavingTime => _supportsDaylightSavingTime;

        public bool HasIanaId => _hasIanaId;

        public static TimeZoneInfo Utc => s_utc;

        public static TimeZoneInfo Local => s_local ??= CreateLocal();

        public static TimeZoneInfo FindSystemTimeZoneById(string id)
        {
            switch (TryFindSystemTimeZoneById(id, out var value, out var e))
            {
                case TimeZoneInfoResult.Success:
                    return value!;
                case TimeZoneInfoResult.InvalidTimeZoneException:
                    throw e!;
                case TimeZoneInfoResult.SecurityException:
                    throw new SecurityException(SR.Format(SR.Security_CannotReadFileData, id), e);
                default:
                    throw new TimeZoneNotFoundException(SR.Format(SR.TimeZoneNotFound_MissingData, id), e);
            }
        }

        public static bool TryFindSystemTimeZoneById(
            string id,
            [NotNullWhen(true)] out TimeZoneInfo? timeZoneInfo) =>
            TryFindSystemTimeZoneById(id, out timeZoneInfo, out _) == TimeZoneInfoResult.Success;

        // UTC in any case is TimeZoneInfo.Utc; other ids come from the catalog: the zones already read (in any case), or
        // the asset's zone of exactly that name, failing as desktop .NET fails to read a zoneinfo file.
        private static TimeZoneInfoResult TryFindSystemTimeZoneById(
            string id,
            out TimeZoneInfo? timeZone,
            out Exception? e)
        {
            if (string.Equals(id, UtcId, StringComparison.OrdinalIgnoreCase))
            {
                timeZone = Utc;
                e = null;
                return TimeZoneInfoResult.Success;
            }

            ArgumentNullException.ThrowIfNull(id);
            if (id.Length == 0 || id.Length > MaxKeyLength || id.Contains('\0'))
            {
                timeZone = null;
                e = null;
                return TimeZoneInfoResult.TimeZoneNotFoundException;
            }

            return Catalog.TryResolve(id, out timeZone, out e);
        }

        public static ReadOnlyCollection<TimeZoneInfo> GetSystemTimeZones() =>
            GetSystemTimeZones(skipSorting: false);

        // UTC and the asset's zones that zone.tab lists, as desktop .NET lists the zones of its zoneinfo directory; the
        // collection is kept until ClearCachedData.
        public static ReadOnlyCollection<TimeZoneInfo> GetSystemTimeZones(bool skipSorting) =>
            Catalog.GetSystemTimeZones(skipSorting);

        public static TimeZoneInfo FromSerializedString(string source)
        {
            ArgumentNullException.ThrowIfNull(source);

            if (source.Length == 0)
            {
                throw new ArgumentException(SR.Format(SR.Argument_InvalidSerializedString, source), nameof(source));
            }

            return StringSerializer.GetDeserializedTimeZoneInfo(source);
        }

        public string ToSerializedString() => StringSerializer.GetSerializedString(this);

        // Without globalization data, as desktop .NET in invariant mode, no id converts.
        public static bool TryConvertIanaIdToWindowsId(
            string ianaId,
            [NotNullWhen(true)] out string? windowsId)
        {
            windowsId = null;
            return false;
        }

        public static bool TryConvertWindowsIdToIanaId(
            string windowsId,
            [NotNullWhen(true)] out string? ianaId) =>
            TryConvertWindowsIdToIanaId(windowsId, null, out ianaId);

        public static bool TryConvertWindowsIdToIanaId(
            string windowsId,
            string? region,
            [NotNullWhen(true)] out string? ianaId)
        {
            ianaId = null;
            return false;
        }

        public static void ClearCachedData()
        {
            s_local = null;
            s_catalog = null;
        }

        public bool Equals(TimeZoneInfo? other) =>
            other != null &&
            string.Equals(_id, other._id, StringComparison.OrdinalIgnoreCase) &&
            HasSameRules(other);

        public override bool Equals(object? obj) => obj is TimeZoneInfo other && Equals(other);

        public override int GetHashCode() =>
            StringComparer.OrdinalIgnoreCase.GetHashCode(_id);

        public override string ToString() => DisplayName;

        private static TimeZoneInfo CreateUtc()
        {
            var definition = new TimeZoneDefinition(
                UtcId,
                0,
                false,
                Array.Empty<TimeZoneTransition>());
            return new TimeZoneInfo(definition, s_transitionResolver);
        }

        private static TimeZoneCatalog Catalog => s_catalog ??= new TimeZoneCatalog();

        private static TimeZoneInfo CreateLocal() => Catalog.CreateLocal();

        // Desktop .NET's rules for the zone: generated from the TZif tables the first time they are asked for.
        private AdjustmentRule[]? GetRawAdjustmentRules()
        {
            var tzif = _tzif;
            if (tzif != null)
            {
                _adjustmentRules = TZif_GenerateAdjustmentRules(_baseUtcOffset, tzif);
                _tzif = null;
            }
            return _adjustmentRules;
        }

        // Bitmap covering the ASCII range. The bits is set for the characters [a-z], [A-Z], [0-9], '/', '-', and '_'.
        private static ReadOnlySpan<byte> AsciiBitmap => [0x00, 0x00, 0x00, 0x00, 0x00, 0xA8, 0xFF, 0x03, 0xFE, 0xFF, 0xFF, 0x87, 0xFE, 0xFF, 0xFF, 0x07];

        private static bool IdContainsAnyDisallowedChars(string zoneId)
        {
            for (int i = 0; i < zoneId.Length; i++)
            {
                int c = zoneId[i];
                if (c > 0x7F)
                {
                    return true;
                }
                int value = c >> 3;
                if ((AsciiBitmap[value] & (1 << (c & 7))) == 0)
                {
                    return true;
                }
            }
            return false;
        }

        // Handle UTC and its aliases per https://github.com/unicode-org/cldr/blob/master/common/bcp47/timezone.xml, as
        // upstream's TimeZoneInfo.Unix.cs does.
        private static bool IsUtcAlias(string id) =>
            id.Equals("Etc/UTC", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("Etc/UCT", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("Etc/Universal", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("Etc/Zulu", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("UCT", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("UTC", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("Universal", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("Zulu", StringComparison.OrdinalIgnoreCase);

        // Desktop .NET's names without globalization data: "(UTC+10:00) Australia/Melbourne", and the TZif abbreviations
        // in effect now; UTC's aliases are "(UTC) Coordinated Universal Time".
        private string PopulateDisplayName()
        {
            if (IsUtcAlias(_id))
            {
                return "(UTC) " + StandardName;
            }
            var offset = _baseUtcOffset;
            var negative = offset < TimeSpan.Zero;
            var hours = negative ? -offset.Hours : offset.Hours;
            var minutes = negative ? -offset.Minutes : offset.Minutes;
            return string.Concat(
                negative ? "(UTC-" : "(UTC+",
                TwoDigits(hours),
                ":",
                TwoDigits(minutes),
                ") ",
                _id);
        }

        private string PopulateStandardDisplayName() =>
            IsUtcAlias(_id) ? InvariantUtcStandardDisplayName : _standardAbbrevName ?? string.Empty;

        private string PopulateDaylightDisplayName() =>
            IsUtcAlias(_id) ? StandardName : _daylightAbbrevName ?? _standardAbbrevName ?? string.Empty;

        private static string TwoDigits(int value) =>
            new string([(char)('0' + value / 10), (char)('0' + value % 10)]);

        // The zones of the time zone asset, read when first asked for and kept until ClearCachedData; UTC's id is UTC.
        private sealed class TimeZoneCatalog
        {
            private readonly string? _localId;
            private readonly TimeZoneDefinition? _localDefinition;
            private readonly ITimeZoneAssetSource _assets;
            private readonly ITimeZoneTransitionResolver _transitions = s_transitionResolver;
            // Ids in any case, as desktop .NET caches the zones it has read.
            private readonly Dictionary<string, TimeZoneInfo> _zones =
                new Dictionary<string, TimeZoneInfo>(StringComparer.OrdinalIgnoreCase) { { UtcId, s_utc } };
            private ReadOnlyCollection<TimeZoneInfo>? _systemTimeZones;
            private ReadOnlyCollection<TimeZoneInfo>? _unsortedSystemTimeZones;

            internal TimeZoneCatalog()
            {
                var snapshot = PlatformServices.TimeZoneCatalogSnapshot;
                _localId = snapshot.LocalId;
                _localDefinition = snapshot.LocalDefinition;
                _assets = snapshot.Assets;
            }

            // Local is its own instance, never the one FindSystemTimeZoneById returns, so only TimeZoneInfo.Local
            // converts as DateTimeKind.Local. Without a zone (TZ unset, or its zone missing or unreadable) it is UTC.
            internal TimeZoneInfo CreateLocal()
            {
                if (_localDefinition != null)
                {
                    return new TimeZoneInfo(_localId!, _localDefinition, _transitions);
                }
                return _localId == null || _localId == UtcId
                    ? new TimeZoneInfo(s_utc._definition, s_utc._transitions)
                    : new TimeZoneInfo(_localId, s_utc._definition, _transitions);
            }

            internal TimeZoneInfoResult TryResolve(string id, out TimeZoneInfo? zone, out Exception? e)
            {
                e = null;
                if (_zones.TryGetValue(id, out zone))
                {
                    return TimeZoneInfoResult.Success;
                }
                var result = TryRead(id, out zone, out e);
                if (result == TimeZoneInfoResult.Success)
                {
                    _zones.Add(id, zone!);
                }
                return result;
            }

            // Upstream's TryGetTimeZoneFromLocalMachineCore over the asset in place of the zoneinfo directory: an id
            // that is no file name, a zone the asset lacks (or no asset), a directory of zones, and data that cannot
            // be read fail as reading their files fails there.
            private TimeZoneInfoResult TryRead(string id, out TimeZoneInfo? zone, out Exception? e)
            {
                zone = null;
                e = null;
                if (id[0] == '/' || IdContainsAnyDisallowedChars(id))
                {
                    e = new TimeZoneNotFoundException(SR.Format(SR.InvalidTimeZone_InvalidId, id));
                    return TimeZoneInfoResult.TimeZoneNotFoundException;
                }
                if (TimeZoneIds.IsUtcFile(id))
                {
                    zone = new TimeZoneInfo(id, s_utc._definition, _transitions);
                    return TimeZoneInfoResult.Success;
                }
                if (!_assets.TryOpen(out var zones, out var failure))
                {
                    if (failure is FileNotFoundException)
                    {
                        e = failure;
                        return TimeZoneInfoResult.TimeZoneNotFoundException;
                    }
                    e = new InvalidTimeZoneException(
                        SR.Format(SR.InvalidTimeZone_InvalidFileData, id, _assets.Path),
                        failure);
                    return TimeZoneInfoResult.InvalidTimeZoneException;
                }
                if (!zones.Asset.Contains(id) && zones.Asset.ContainsDirectory(id))
                {
                    // A directory cannot be opened as a zone's file.
                    e = new UnauthorizedAccessException(SR.Format(SR.UnauthorizedAccess_IODenied_Path, id));
                    return TimeZoneInfoResult.SecurityException;
                }
                try
                {
                    zone = new TimeZoneInfo(id, zones.Definitions.Resolve(id), _transitions);
                    return TimeZoneInfoResult.Success;
                }
                catch (FileNotFoundException missing)
                {
                    // Desktop .NET blames the directory when the zone's own directory is missing too.
                    var path = id[id.Length - 1] == '/' ? id.Substring(0, id.Length - 1) : id;
                    var slash = path.LastIndexOf('/');
                    e = slash > 0 && !zones.Asset.ContainsDirectory(path.Substring(0, slash))
                        ? new DirectoryNotFoundException(SR.Format(SR.IO_PathNotFound_Path, id))
                        : missing;
                    return TimeZoneInfoResult.TimeZoneNotFoundException;
                }
                catch (PlatformNotSupportedException invalid)
                {
                    e = new InvalidTimeZoneException(SR.Format(SR.InvalidTimeZone_InvalidFileData, id, id), invalid);
                    return TimeZoneInfoResult.InvalidTimeZoneException;
                }
            }

            // UTC and the zones zone.tab lists that can be read, as desktop .NET lists its zoneinfo directory; none
            // but UTC without an asset or when zone.tab cannot be read.
            internal ReadOnlyCollection<TimeZoneInfo> GetSystemTimeZones(bool skipSorting)
            {
                if ((skipSorting ? _unsortedSystemTimeZones : _systemTimeZones) is { } cached)
                {
                    return cached;
                }

                var zones = new List<TimeZoneInfo> { s_utc };
                if (_assets.TryOpen(out var opened, out _))
                {
                    foreach (var id in ReadZoneTable(opened.Asset))
                    {
                        if (string.Equals(id, UtcId, StringComparison.OrdinalIgnoreCase) || !opened.Asset.Contains(id))
                        {
                            continue;
                        }
                        if (TryResolve(id, out var zone, out _) == TimeZoneInfoResult.Success && !zones.Contains(zone!))
                        {
                            zones.Add(zone!);
                        }
                    }
                }

                var array = zones.ToArray();
                if (skipSorting)
                {
                    return _unsortedSystemTimeZones = new ReadOnlyCollection<TimeZoneInfo>(array);
                }
                // sort by BaseUtcOffset first and by DisplayName second - this is similar to the Windows Date/Time control
                // panel
                Array.Sort(array, static (x, y) =>
                {
                    int comparison = x.BaseUtcOffset.CompareTo(y.BaseUtcOffset);
                    return comparison == 0 ? string.CompareOrdinal(x.DisplayName, y.DisplayName) : comparison;
                });
                return _systemTimeZones = _unsortedSystemTimeZones = new ReadOnlyCollection<TimeZoneInfo>(array);
            }

            private static List<string> ReadZoneTable(TimeZoneAsset asset)
            {
                try
                {
                    return TimeZoneTable.ReadIds(asset);
                }
                catch (PlatformNotSupportedException)
                {
                    return [];
                }
            }
        }
    }
}
