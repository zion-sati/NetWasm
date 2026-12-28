// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>Someone asked for a whole module while the .whole file is there (netwasm-site-modules.mjs).</summary>
internal sealed class LoadPatchServerFinder(IDevelopmentServerReader servers) : ILoadPatchServerFinder
{
    private const string WholeSuffix = ".whole";

    private readonly IDevelopmentServerReader _servers = servers ?? throw new ArgumentNullException(nameof(servers));

    public bool Serves(string siteMapPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(siteMapPath);
        return !File.Exists(siteMapPath + WholeSuffix) && _servers.Read(siteMapPath) is { LoadPatches: true };
    }
}
