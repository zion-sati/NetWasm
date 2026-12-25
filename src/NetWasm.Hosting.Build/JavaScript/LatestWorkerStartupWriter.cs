// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.JavaScript;

// An edit replaces the files of a site under a page that stays, and may start a worker later.
internal sealed class LatestWorkerStartupWriter : IWorkerStartupWriter
{
    public WorkerStartup Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new($"  const startup = await {BrowserHostSource.ReadLatestStartup};{System.Environment.NewLine}", "startup");
    }
}
