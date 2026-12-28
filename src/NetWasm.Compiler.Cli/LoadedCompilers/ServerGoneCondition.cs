// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Holds once the development server is gone, which ends with its `dotnet watch`.</summary>
internal sealed class ServerGoneCondition(string serverPath, IDevelopmentServerFinder servers, TimeProvider clock) : IEndingCondition
{
    // The first build comes before the server; later one may take another's place.
    private static readonly TimeSpan Starts = TimeSpan.FromMinutes(2), Restarts = TimeSpan.FromSeconds(30);

    private readonly string _serverPath = serverPath ?? throw new ArgumentNullException(nameof(serverPath));
    private readonly IDevelopmentServerFinder _servers = servers ?? throw new ArgumentNullException(nameof(servers));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private long _seen = clock.GetTimestamp();
    private TimeSpan _limit = Starts;

    public string? Reason => null;

    public bool Holds()
    {
        if (!_servers.Runs(_serverPath)) return _clock.GetElapsedTime(_seen) >= _limit;
        (_seen, _limit) = (_clock.GetTimestamp(), Restarts);
        return false;
    }
}
