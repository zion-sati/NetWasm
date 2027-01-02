// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.HotReload;

namespace NetWasm.Hosting.Build.MsBuild;

/// <summary>Whether this build may leave a module as it was and write only what a page that loads it needs beside it.</summary>
public sealed class NetWasmFindLoadPatchServerTask : Microsoft.Build.Utilities.Task
{
    private readonly ILoadPatchServerFinder _servers;

    public NetWasmFindLoadPatchServerTask() : this(new LoadPatchServerFinder(new DevelopmentServerReader(new RunningProcessFinder(new ProcessExitReader())))) { }

    internal NetWasmFindLoadPatchServerTask(ILoadPatchServerFinder servers)
    {
        _servers = servers ?? throw new ArgumentNullException(nameof(servers));
    }

    [Required] public string SiteMapPath { get; set; } = string.Empty;

    [Output] public bool Serves { get; private set; }

    public override bool Execute()
    {
        Serves = _servers.Serves(SiteMapPath);
        return true;
    }
}
