// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.Runtime.InteropServices.Sidecars;

    // The program's time zone asset (<program>.wasm.tz-info under the sidecar mount), opened, checked and indexed the
    // first time a zone is needed and kept for the process, the failure too. A program that reads only UTC, or local
    // time with TZ unset, never opens it.
    internal sealed class TimeZoneAssetSource(
        string assetName,
        ITimeZoneAssetFileOpener files,
        ITimeZoneAssetParser assets,
        ITimeZoneDefinitionResolverFactory definitions) : ITimeZoneAssetSource
    {
        // The IANA release the SDK writes the asset from and the runtime was qualified against.
        internal const string RequiredDataVersion = "2026c";

        private readonly string _assetName = assetName ?? throw new ArgumentNullException();
        private readonly ITimeZoneAssetFileOpener _files = files ?? throw new ArgumentNullException();
        private readonly ITimeZoneAssetParser _assets = assets ?? throw new ArgumentNullException();
        private readonly ITimeZoneDefinitionResolverFactory _definitions =
            definitions ?? throw new ArgumentNullException();
        private TimeZoneAssetZones? _zones;
        private Exception? _failure;

        public string Path => SidecarDescriptor.MountPath + "/" + _assetName;

        public bool TryOpen(
            [NotNullWhen(true)] out TimeZoneAssetZones? zones,
            [NotNullWhen(false)] out Exception? failure)
        {
            if (_zones == null && _failure == null)
            {
                Open();
            }
            zones = _zones;
            failure = _failure;
            return zones != null;
        }

        private void Open()
        {
            ITimeZoneAssetFile file;
            try
            {
                file = _files.Open(_assetName);
            }
            catch (PlatformNotSupportedException missing)
            {
                _failure = new FileNotFoundException(SR.Format(SR.IO_FileNotFound_FileName, Path), Path, missing);
                return;
            }
            try
            {
                var asset = _assets.Parse(file);
                if (asset.DataVersion != RequiredDataVersion)
                {
                    throw new TimeZoneAssetValidationException(
                        "asset data version is '" + asset.DataVersion + "', not '" + RequiredDataVersion + "'");
                }
                _zones = new TimeZoneAssetZones(asset, _definitions.Create(asset));
            }
            catch (PlatformNotSupportedException invalid)
            {
                _failure = invalid;
            }
        }
    }
}
