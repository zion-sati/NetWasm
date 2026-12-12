// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.IO;

    // The local time zone, read as desktop .NET reads it on Unix with an embedded database: TZ names a zone of the
    // time zone asset, a leading ':' aside. Unset or empty, an absolute path, or a zone that is missing or cannot be
    // read makes local time UTC. UTC's aliases need no data, so only another zone opens the asset; lookups open it
    // otherwise, through the snapshot.
    internal sealed class LocalTimePreflightValidator(
        IEnvironmentVariableReader environment,
        ITimeZoneAssetSource assets,
        ILocalTimeOffsetResolverFactory offsets,
        ILocalTimeOffsetResolver utcFallback,
        ILocalTimeOffsetResolverInstaller installer,
        ITimeZoneCatalogSnapshotInstaller catalogs) : ILocalTimePreflightValidator
    {
        private readonly IEnvironmentVariableReader _environment =
            environment ?? throw new ArgumentNullException();
        private readonly ITimeZoneAssetSource _assets =
            assets ?? throw new ArgumentNullException();
        private readonly ILocalTimeOffsetResolverFactory _offsets =
            offsets ?? throw new ArgumentNullException();
        private readonly ILocalTimeOffsetResolver _utcFallback =
            utcFallback ?? throw new ArgumentNullException();
        private readonly ILocalTimeOffsetResolverInstaller _installer =
            installer ?? throw new ArgumentNullException();
        private readonly ITimeZoneCatalogSnapshotInstaller _catalogs =
            catalogs ?? throw new ArgumentNullException();

        public void Validate()
        {
            var id = LocalId(_environment.Read("TZ"));
            TimeZoneDefinition? definition = null;
            if (id != null && !TimeZoneIds.IsUtcFile(id))
            {
                definition = TryResolve(id);
                if (definition == null)
                {
                    id = null;
                }
            }
            _installer.Install(definition == null ? _utcFallback : _offsets.Create(definition));
            _catalogs.Install(new TimeZoneCatalogSnapshot(id, definition, _assets));
        }

        private TimeZoneDefinition? TryResolve(string id)
        {
            if (!_assets.TryOpen(out var zones, out _))
            {
                return null;
            }
            try
            {
                return zones.Definitions.Resolve(id);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (PlatformNotSupportedException)
            {
                return null;
            }
        }

        // Upstream's GetTzEnvironmentVariable and TryGetLocalTzFile with its embedded database: the id TZ names, or
        // none for UTC.
        private static string? LocalId(string? timeZone)
        {
            if (string.IsNullOrEmpty(timeZone))
            {
                return null;
            }
            if (timeZone[0] == ':')
            {
                timeZone = timeZone.Substring(1);
            }
            return timeZone.Length == 0 || timeZone[0] == '/' ? null : timeZone;
        }
    }
}
