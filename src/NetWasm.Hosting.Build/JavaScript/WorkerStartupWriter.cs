// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class WorkerStartupWriter : IWorkerStartupWriter
{
    private readonly IWorkerStartupWriter _pinned;
    private readonly IWorkerStartupWriter _latest;

    public WorkerStartupWriter(IWorkerStartupWriter pinned, IWorkerStartupWriter latest)
    {
        _pinned = pinned ?? throw new ArgumentNullException(nameof(pinned));
        _latest = latest ?? throw new ArgumentNullException(nameof(latest));
    }

    public WorkerStartup Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.OpensLatestBuild ? _latest : _pinned).Write(request);
    }
}
