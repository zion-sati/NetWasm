// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

// An edit replaces the files of a site under a page that stays, and may start a worker later.
internal sealed class LatestWorkerFactoryWriter : IWorkerFactoryWriter
{
    public string Write(WorkerClientEntryRequest request, string factory)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(factory);
        return $$"""
            export async function createWorker(options) {
              const files = await {{BrowserHostSource.ReadLatestStartup}};
              return {{factory}}(options);
            }

            """;
    }
}
