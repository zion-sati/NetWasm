// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>
/// Reads the file that netwasm-dev-server.mjs keeps beside the site map while it runs. A server that was killed leaves the
/// file, so its process counts too. Someone asked for a whole module while the .whole file is there (netwasm-site-modules.mjs).
/// </summary>
internal sealed class LoadPatchServerFinder(IRunningProcessFinder processes) : ILoadPatchServerFinder
{
    private const string StateSuffix = ".server.json";
    private const string WholeSuffix = ".whole";

    public bool Serves(string siteMapPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(siteMapPath);
        var state = siteMapPath + StateSuffix;
        return File.Exists(state) && !File.Exists(siteMapPath + WholeSuffix)
            && Read(state) is { LoadPatches: true } session && processes.IsRunning(session.Pid);
    }

    private static DevelopmentServerState? Read(string path)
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
