// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Collections.Generic;
    using System.IO;

    internal sealed class TimeZoneDefinitionResolver : ITimeZoneDefinitionResolver
    {
        private readonly TimeZoneAsset _asset;
        private readonly ITimeZoneTzifReader _tzif;
        private readonly Dictionary<string, TimeZoneAssetEntry> _zones;
        private readonly Dictionary<string, TimeZoneDefinition> _definitions =
            new Dictionary<string, TimeZoneDefinition>(StringComparer.Ordinal);

        internal TimeZoneDefinitionResolver(
            TimeZoneAsset asset,
            ITimeZoneTzifReader tzif)
        {
            _asset = asset ?? throw new ArgumentNullException();
            _tzif = tzif ?? throw new ArgumentNullException();
            _zones = new Dictionary<string, TimeZoneAssetEntry>(
                asset.Zones.Length,
                StringComparer.Ordinal);
            foreach (var zone in asset.Zones)
            {
                _zones.Add(zone.Name, zone);
            }
        }

        public TimeZoneDefinition Resolve(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException();
            }
            if (_definitions.TryGetValue(name, out var definition))
            {
                return definition;
            }
            if (!_zones.TryGetValue(name, out var zone))
            {
                // As desktop .NET opens a zone's file in its zoneinfo directory.
                throw new FileNotFoundException(SR.Format(SR.IO_FileNotFound_FileName, name), name);
            }
            definition = _tzif.Read(zone.Name, _asset.ReadPayload(zone));
            _definitions.Add(name, definition);
            return definition;
        }
    }
}
