// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>The server keeps its file only while it runs, and one that was killed leaves the file, so its process counts too.</summary>
internal sealed class DevelopmentServerFinder(IRunningProcessReader processes) : IDevelopmentServerFinder
{
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));

    public bool Runs(string serverPath)
    {
        ArgumentNullException.ThrowIfNull(serverPath);
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(serverPath), LoadedCompilerStartJsonContext.Default.DevelopmentServerState)
                is { Pid: > 0 } server && _processes.Read(server.Pid) is not null;
        }
        // It is not there, or being written.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }
}
