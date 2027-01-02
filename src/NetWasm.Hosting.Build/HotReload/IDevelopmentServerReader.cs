// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

internal interface IDevelopmentServerReader
{
    /// <summary>What the SDK's development server for a site says of itself, or null if none runs.</summary>
    DevelopmentServerState? Read(string siteMapPath);
}
