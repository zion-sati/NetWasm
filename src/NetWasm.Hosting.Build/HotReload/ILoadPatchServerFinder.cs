// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>Finds whether the SDK's development server serves a site now and holds each request that needs a whole module.</summary>
internal interface ILoadPatchServerFinder
{
    bool Serves(string siteMapPath);
}
