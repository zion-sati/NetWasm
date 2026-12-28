// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>
/// Reads the file that netwasm-dev-server.mjs keeps beside the site map while it runs. A server that was killed leaves the
/// file, so its process counts too.
/// </summary>
internal sealed class DevelopmentServerReader(IRunningProcessFinder processes) : IDevelopmentServerReader
{
    private readonly IRunningProcessFinder _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public DevelopmentServerState? Read(string siteMapPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(siteMapPath);
        var state = siteMapPath + ".server.json";
        return File.Exists(state) && Parse(state) is { } server && _processes.IsRunning(server.Pid) ? server : null;
    }

    private static DevelopmentServerState? Parse(string path)
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(path), HotReloadJsonContext.Default.DevelopmentServerState);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            // The server starts or ends at this moment.
            return null;
        }
    }
}
