// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class WorkerFactoryWriter : IWorkerFactoryWriter
{
    private readonly IWorkerFactoryWriter _listed;
    private readonly IWorkerFactoryWriter _latest;

    public WorkerFactoryWriter(IWorkerFactoryWriter listed, IWorkerFactoryWriter latest)
    {
        _listed = listed ?? throw new ArgumentNullException(nameof(listed));
        _latest = latest ?? throw new ArgumentNullException(nameof(latest));
    }

    public string Write(WorkerClientEntryRequest request, string factory)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.OpensLatestBuild ? _latest : _listed).Write(request, factory);
    }
}
