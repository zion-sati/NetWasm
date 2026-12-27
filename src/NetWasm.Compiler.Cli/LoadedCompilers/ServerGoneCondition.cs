// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>
/// Holds once the development server is gone, which ends with its `dotnet watch`. It keeps its file only while it runs, and one
/// that was killed leaves the file, so its process counts too.
/// </summary>
internal sealed class ServerGoneCondition(string serverPath, IRunningProcessReader processes, TimeProvider clock) : IEndingCondition
{
    // The first build comes before the server; later one may take another's place.
    private static readonly TimeSpan Starts = TimeSpan.FromMinutes(2), Restarts = TimeSpan.FromSeconds(30);

    private readonly string _serverPath = serverPath ?? throw new ArgumentNullException(nameof(serverPath));
    private readonly IRunningProcessReader _processes = processes ?? throw new ArgumentNullException(nameof(processes));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private long _seen = clock.GetTimestamp();
    private TimeSpan _limit = Starts;

    public bool Holds()
    {
        if (!Runs()) return _clock.GetElapsedTime(_seen) >= _limit;
        (_seen, _limit) = (_clock.GetTimestamp(), Restarts);
        return false;
    }

    private bool Runs()
    {
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllBytes(_serverPath), LoadedCompilerStartJsonContext.Default.DevelopmentServerState)
                is { Pid: > 0 } server && _processes.Read(server.Pid) is not null;
        }
        // It is not there, or being written.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }
}
