// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal sealed class TimeZoneDefinitionResolverFactory(
        ITimeZoneTzifReader tzif) :
        ITimeZoneDefinitionResolverFactory
    {
        private readonly ITimeZoneTzifReader _tzif =
            tzif ?? throw new ArgumentNullException();

        public ITimeZoneDefinitionResolver Create(TimeZoneAsset asset) =>
            new TimeZoneDefinitionResolver(asset, _tzif);
    }
}
